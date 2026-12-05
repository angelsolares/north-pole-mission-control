using System.Buffers.Text;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NorthPole.Api.Data;
using NorthPole.Api.Workshop;
using NorthPole.Core.Catalog;
using NorthPole.Core.Workshop;

namespace NorthPole.Api.Endpoints;

public sealed record CityDto(string Id, string Name, string CountryCode);

public sealed record SendLetterRequest(string? FirstName, string? CityId, string? Wish);

/// <summary>Returned once, to the sender only. <c>TrackingCode</c> is the key to their own letter.</summary>
public sealed record LetterReceipt(Guid OrderId, string TrackingCode, string PublicName, string City, string Category, string Emoji);

public sealed record TimelineEntry(DateTimeOffset At, WorkshopEventKind Kind, Stage? Stage, string Message);

public sealed record LetterStatus(
    Guid OrderId,
    string FirstName,
    string Wish,
    string City,
    string CountryCode,
    string Category,
    string Emoji,
    Stage Stage,
    Stage? ParkedFrom,
    string? Elf,
    int TotalRetries,
    int ReworkCount,
    double? RetryInSeconds,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt,
    IReadOnlyList<TimelineEntry> Timeline);

public sealed record StormResponse(DateTimeOffset? EndsAt);

public static class RateLimitPolicies
{
    public const string Letters = "letters";
    public const string Storm = "storm";
    public const string Rescue = "rescue";
}

public static class NorthPoleApi
{
    public const int MinWishLength = 3;
    public const int MaxWishLength = 140;

    public static IEndpointRouteBuilder MapNorthPoleApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/cities", ListCities)
            .WithSummary("Cities a letter can come from");

        api.MapPost("/letters", SendLetter)
            .RequireRateLimiting(RateLimitPolicies.Letters)
            .WithSummary("Send a letter to Santa; it becomes a gift order on the live floor");

        api.MapGet("/letters/{trackingCode}", GetLetter)
            .WithSummary("Track your own letter, including its full history");

        api.MapGet("/workshop", (WorkshopEngine engine) => TypedResults.Ok(engine.Snapshot()))
            .WithSummary("Current state of the whole workshop (same data the live floor receives)");

        api.MapPost("/workshop/storm", StartStorm)
            .RequireRateLimiting(RateLimitPolicies.Storm)
            .WithSummary("Unleash a blizzard: higher failure rates to show retries and circuit breakers");

        api.MapPost("/workshop/help-desk/{orderId:guid}/rescue", Rescue)
            .RequireRateLimiting(RateLimitPolicies.Rescue)
            .WithSummary("Send a gift parked at the Help Desk back to its station");

        // Unknown API routes get a real 404 instead of the single-page app's index.html.
        api.MapFallback(() => TypedResults.NotFound());

        return app;
    }

    private static Ok<IEnumerable<CityDto>> ListCities() =>
        TypedResults.Ok(CityCatalog.All.OrderBy(c => c.Name, StringComparer.Ordinal).Select(c => new CityDto(c.Id, c.Name, c.CountryCode)));

    private static async Task<Results<Created<LetterReceipt>, ValidationProblem>> SendLetter(
        SendLetterRequest request,
        NorthPoleDbContext db,
        WorkshopEngine engine,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();

        var firstName = request.FirstName?.Trim();
        if (!PublicName.IsValid(firstName))
        {
            errors["firstName"] = [$"Use up to {PublicName.MaxLength} letters for your first name."];
        }

        var city = request.CityId is null ? null : CityCatalog.Find(request.CityId);
        if (city is null)
        {
            errors["cityId"] = ["Pick a city from the list."];
        }

        var wish = request.Wish?.Trim() ?? string.Empty;
        if (wish.Length is < MinWishLength or > MaxWishLength)
        {
            errors["wish"] = [$"Your wish should be {MinWishLength} to {MaxWishLength} characters."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var now = time.GetUtcNow();
        var order = GiftOrder.FromLetter(Guid.CreateVersion7(now), firstName!, city!, wish, isVisitor: true, now);
        var trackingCode = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16));

        // Saved before it reaches the floor, so the tracking code works from the very first second.
        db.Orders.Add(new OrderRecord
        {
            Id = order.Id,
            TrackingCode = trackingCode,
            FirstName = order.FirstName,
            CityId = city!.Id,
            Wish = order.Wish,
            CategoryKey = order.Category.Key,
            IsVisitor = true,
            Stage = Stage.Sorting,
            CreatedAt = now.UtcDateTime,
            UpdatedAt = now.UtcDateTime,
        });
        await db.SaveChangesAsync(cancellationToken);

        engine.Accept(order);

        return TypedResults.Created(
            $"/api/letters/{trackingCode}",
            new LetterReceipt(order.Id, trackingCode, PublicName.From(order.FirstName), city.Name, order.Category.Label, order.Category.Emoji));
    }

    private static async Task<Results<Ok<LetterStatus>, NotFound>> GetLetter(
        string trackingCode,
        NorthPoleDbContext db,
        WorkshopEngine engine,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var record = await db.Orders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.TrackingCode == trackingCode, cancellationToken);
        if (record is null)
        {
            return TypedResults.NotFound();
        }

        // Live state from the engine when the gift is on the floor; stored state otherwise.
        var view = engine.FindOrder(record.Id) ?? OrderMapping.ToGiftOrder(record).ToView(time.GetUtcNow());

        var timeline = await db.Events.AsNoTracking()
            .Where(e => e.OrderId == record.Id)
            .OrderBy(e => e.Id)
            .Take(60)
            .Select(e => new { e.At, e.Kind, e.Stage, e.Message })
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(new LetterStatus(
            view.Id,
            view.FirstName,
            view.Wish,
            view.CityName,
            view.CountryCode,
            view.CategoryLabel,
            view.Emoji,
            view.Stage,
            view.ParkedFrom,
            view.ElfName,
            view.TotalRetries,
            view.ReworkCount,
            view.RetryInSeconds,
            view.CreatedAt,
            view.CompletedAt,
            [.. timeline.Select(e => new TimelineEntry(new DateTimeOffset(DateTime.SpecifyKind(e.At, DateTimeKind.Utc)), e.Kind, e.Stage, e.Message))]));
    }

    private static Results<Accepted<StormResponse>, ProblemHttpResult> StartStorm(WorkshopEngine engine)
    {
        if (!engine.TryStartStorm())
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The sky is still clearing",
                detail: "A blizzard is already raging or just ended. Try again in a little while.");
        }

        return TypedResults.Accepted((string?)null, new StormResponse(engine.Snapshot().Storm.EndsAt));
    }

    private static Results<Accepted, NotFound, ProblemHttpResult> Rescue(Guid orderId, WorkshopEngine engine)
    {
        if (engine.TryRescue(orderId))
        {
            return TypedResults.Accepted((string?)null);
        }

        return engine.FindOrder(orderId) is null
            ? TypedResults.NotFound()
            : TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "That gift is not at the Help Desk");
    }
}
