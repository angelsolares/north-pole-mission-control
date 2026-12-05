using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NorthPole.Api.Data;
using NorthPole.Core.Catalog;
using NorthPole.Core.Workshop;
using Polly;
using Polly.Registry;

namespace NorthPole.Api.Workshop;

/// <summary>
/// Hand-off between the simulation and the database. The engine never waits on I/O: it drops its
/// changes here and the <see cref="PersistenceWriter"/> saves them in batches.
/// </summary>
public sealed class PersistenceBuffer
{
    // Bounded so a database outage cannot grow memory without limit. The engine stays the source
    // of truth for live state, so dropping the oldest unsaved batch only loses audit history.
    private readonly Channel<WorkshopChanges> _channel = Channel.CreateBounded<WorkshopChanges>(
        new BoundedChannelOptions(5_000) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    public ChannelReader<WorkshopChanges> Reader => _channel.Reader;

    public void Enqueue(WorkshopChanges changes) => _channel.Writer.TryWrite(changes);
}

/// <summary>Write-behind: batches engine changes once a second and upserts them, retrying transient failures.</summary>
public sealed partial class PersistenceWriter(
    PersistenceBuffer queue,
    IServiceScopeFactory scopes,
    ResiliencePipelineProvider<string> pipelines,
    IOptions<WorkshopHostingOptions> options,
    TimeProvider time,
    ILogger<PersistenceWriter> logger) : BackgroundService
{
    public const string PipelineName = "db-writes";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        var pipeline = pipelines.GetPipeline(PipelineName);
        var nextCleanup = time.GetUtcNow().AddMinutes(1);

        while (await queue.Reader.WaitToReadAsync(stoppingToken))
        {
            // Let a second's worth of changes pile up, then write them in one transaction.
            await Task.Delay(TimeSpan.FromMilliseconds(settings.PersistBatchMilliseconds), time, stoppingToken);

            var orders = new Dictionary<Guid, OrderView>();
            var events = new List<WorkshopEvent>();
            while (queue.Reader.TryRead(out var changes))
            {
                foreach (var order in changes.Orders)
                {
                    orders[order.Id] = order; // latest state wins
                }

                events.AddRange(changes.Events);
            }

            try
            {
                await pipeline.ExecuteAsync(token => new ValueTask(SaveAsync(orders.Values, events, token)), stoppingToken);

                if (time.GetUtcNow() >= nextCleanup)
                {
                    await CleanupAsync(settings, stoppingToken);
                    nextCleanup = time.GetUtcNow().AddMinutes(10);
                }
            }
#pragma warning disable CA1031 // A failed batch is logged and skipped; the writer must keep running.
            catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
            {
                LogBatchDropped(logger, orders.Count, events.Count, ex);
            }
        }
    }

    private async Task SaveAsync(IReadOnlyCollection<OrderView> orders, IReadOnlyList<WorkshopEvent> events, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NorthPoleDbContext>();
        var now = time.GetUtcNow().UtcDateTime;

        var ids = orders.Select(o => o.Id).ToList();
        var existing = await db.Orders.Where(o => ids.Contains(o.Id)).ToDictionaryAsync(o => o.Id, cancellationToken);

        foreach (var view in orders)
        {
            if (!existing.TryGetValue(view.Id, out var record))
            {
                record = new OrderRecord
                {
                    Id = view.Id,
                    FirstName = view.FirstName,
                    CityId = view.CityId,
                    Wish = view.Wish,
                    CategoryKey = view.CategoryKey,
                    IsVisitor = view.IsVisitor,
                    CreatedAt = view.CreatedAt.UtcDateTime,
                };
                db.Orders.Add(record);
            }

            OrderMapping.Apply(view, record, now);
        }

        db.Events.AddRange(events.Select(e => new EventRecord
        {
            Sequence = e.Sequence,
            OrderId = e.OrderId,
            Kind = e.Kind,
            Stage = e.Stage,
            Elf = e.Elf,
            Message = e.Message,
            At = e.At.UtcDateTime,
        }));

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task CleanupAsync(WorkshopHostingOptions settings, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NorthPoleDbContext>();
        var now = time.GetUtcNow().UtcDateTime;
        var cutoff = now.AddHours(-settings.RetentionHours);
        var visitorCutoff = now.AddDays(-settings.VisitorRetentionDays);

        var events = await db.Events.Where(e => e.At < cutoff).ExecuteDeleteAsync(cancellationToken);
        var simulated = await db.Orders
            .Where(o => !o.IsVisitor && o.CompletedAt != null && o.CompletedAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken);
        var visitors = await db.Orders
            .Where(o => o.IsVisitor && o.CreatedAt < visitorCutoff)
            .ExecuteDeleteAsync(cancellationToken);

        LogCleanup(logger, events, simulated, visitors);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Dropped a persistence batch of {Orders} orders and {Events} events")]
    private static partial void LogBatchDropped(ILogger logger, int orders, int events, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Retention cleanup removed {Events} events, {Simulated} simulated and {Visitors} visitor orders")]
    private static partial void LogCleanup(ILogger logger, int events, int simulated, int visitors);
}

/// <summary>Prepares the database and puts unfinished gifts back on the floor before the loop starts.</summary>
public sealed partial class WorkshopBootstrapper(
    IServiceScopeFactory scopes,
    DatabaseOptions databaseOptions,
    WorkshopEngine engine,
    ILogger<WorkshopBootstrapper> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NorthPoleDbContext>();
        await DatabaseSetup.PrepareSchemaAsync(db, databaseOptions, cancellationToken);

        var unfinished = await db.Orders.AsNoTracking()
            .Where(o => o.Stage != Stage.SleighLoaded)
            .ToListAsync(cancellationToken);

        foreach (var record in unfinished)
        {
            engine.Restore(OrderMapping.ToGiftOrder(record));
        }

        engine.SetLoadedTotal(await db.Orders.CountAsync(o => o.Stage == Stage.SleighLoaded, cancellationToken));
        LogRestored(logger, unfinished.Count, databaseOptions.Provider);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "Restored {Count} unfinished gifts from {Provider}")]
    private static partial void LogRestored(ILogger logger, int count, DatabaseProvider provider);
}

internal static class OrderMapping
{
    public static void Apply(OrderView view, OrderRecord record, DateTime now)
    {
        record.Stage = view.Stage;
        record.ParkedFrom = view.ParkedFrom;
        record.Attempts = view.Attempts;
        record.TotalRetries = view.TotalRetries;
        record.ReworkCount = view.ReworkCount;
        record.CompletedAt = view.CompletedAt?.UtcDateTime;
        record.UpdatedAt = now;
    }

    public static GiftOrder ToGiftOrder(OrderRecord record) => GiftOrder.Rehydrate(
        record.Id,
        record.FirstName,
        CityCatalog.Find(record.CityId) ?? CityCatalog.All[0],
        record.Wish,
        ToyCatalog.Find(record.CategoryKey),
        record.IsVisitor,
        new DateTimeOffset(DateTime.SpecifyKind(record.CreatedAt, DateTimeKind.Utc)),
        record.Stage,
        record.ParkedFrom,
        record.TotalRetries,
        record.ReworkCount,
        record.CompletedAt is { } done ? new DateTimeOffset(DateTime.SpecifyKind(done, DateTimeKind.Utc)) : null);
}
