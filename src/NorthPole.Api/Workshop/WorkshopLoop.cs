using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using NorthPole.Core.Catalog;
using NorthPole.Core.Workshop;

namespace NorthPole.Api.Workshop;

/// <summary>
/// The heartbeat: ticks the engine, feeds it background letters, hands changes to the
/// persistence writer and broadcasts frames to every viewer.
/// </summary>
public sealed partial class WorkshopLoop(
    WorkshopEngine engine,
    PersistenceBuffer persistence,
    ViewerTracker viewers,
    ActivityFeed feed,
    IHubContext<WorkshopHub, IWorkshopClient> hub,
    IOptions<WorkshopHostingOptions> options,
    TimeProvider time,
    ILogger<WorkshopLoop> logger) : BackgroundService
{
    private readonly Random _random = new();
    private readonly List<WorkshopEvent> _unsent = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        var idleAfter = TimeSpan.FromSeconds(settings.IdleAfterSeconds);
        var nextLetterAt = time.GetUtcNow();
        var nextBroadcastAt = time.GetUtcNow();
        var wasIdle = false;

        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(settings.TickMilliseconds), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var now = time.GetUtcNow();
                var idle = viewers.IsIdle(idleAfter);
                if (idle != wasIdle)
                {
                    LogIdleChanged(logger, idle);
                    wasIdle = idle;
                }

                if (!idle)
                {
                    if (settings.SimulatedLetters && now >= nextLetterAt)
                    {
                        AddSimulatedLetter(settings, now);
                        var gap = settings.MinSecondsBetweenLetters
                            + (_random.NextDouble() * (settings.MaxSecondsBetweenLetters - settings.MinSecondsBetweenLetters));
                        nextLetterAt = now.AddSeconds(gap);
                    }

                    engine.Tick();
                }

                // Always drain, even while idle: a letter posted through the API must still be saved.
                var changes = engine.TakeChanges();
                if (!changes.IsEmpty)
                {
                    persistence.Enqueue(changes);
                    feed.Add(changes.Events);
                    _unsent.AddRange(changes.Events);
                }

                if (!idle && now >= nextBroadcastAt)
                {
                    await hub.Clients.All.Frame(new WorkshopFrame(engine.Snapshot(), [.. _unsent], viewers.Viewers));
                    _unsent.Clear();
                    nextBroadcastAt = now.AddMilliseconds(settings.BroadcastMilliseconds);
                }
            }
#pragma warning disable CA1031 // The heartbeat must survive any single bad tick.
            catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
            {
                LogTickFailed(logger, ex);
            }
        }
    }

    private void AddSimulatedLetter(WorkshopHostingOptions settings, DateTimeOffset now)
    {
        if (engine.WorkInProgress >= settings.MaxWorkInProgress)
        {
            return;
        }

        var draft = SampleLetters.Next(_random);
        var city = CityCatalog.Find(draft.CityId)!;
        engine.Accept(GiftOrder.FromLetter(Guid.CreateVersion7(now), draft.FirstName, city, draft.Wish, isVisitor: false, now));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Workshop idle state changed: idle = {Idle}")]
    private static partial void LogIdleChanged(ILogger logger, bool idle);

    [LoggerMessage(Level = LogLevel.Error, Message = "Workshop tick failed")]
    private static partial void LogTickFailed(ILogger logger, Exception exception);
}
