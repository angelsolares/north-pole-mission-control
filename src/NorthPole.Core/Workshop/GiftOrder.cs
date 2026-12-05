using NorthPole.Core.Catalog;

namespace NorthPole.Core.Workshop;

/// <summary>
/// A letter to Santa turned into a work order. Mutable, and owned by <see cref="WorkshopEngine"/>:
/// code outside the engine only ever sees immutable <see cref="OrderView"/> copies.
/// </summary>
public sealed class GiftOrder
{
    public required Guid Id { get; init; }
    public required string FirstName { get; init; }
    public required City City { get; init; }
    public required string Wish { get; init; }
    public required ToyCategory Category { get; init; }

    /// <summary>Letters from real visitors jump ahead of simulated ones in every queue.</summary>
    public required bool IsVisitor { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public Stage Stage { get; internal set; } = Stage.Sorting;

    /// <summary>Failures at the current station. Resets when the gift moves on.</summary>
    public int Attempts { get; internal set; }

    public int TotalRetries { get; internal set; }
    public int ReworkCount { get; internal set; }

    /// <summary>Station the gift was at when it was parked at the Help Desk.</summary>
    public Stage? ParkedFrom { get; internal set; }

    public DateTimeOffset EnqueuedAt { get; internal set; }

    /// <summary>Backoff: the gift may not be picked up again before this time.</summary>
    public DateTimeOffset? NotBefore { get; internal set; }

    public string? ElfName { get; internal set; }
    public DateTimeOffset? CompletedAt { get; internal set; }

    public string PublicLabel => $"{PublicName.From(FirstName)} in {City.Name}";

    /// <summary>A brand-new order from a letter. The wish text decides the toy category.</summary>
    public static GiftOrder FromLetter(Guid id, string firstName, City city, string wish, bool isVisitor, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(firstName);
        ArgumentNullException.ThrowIfNull(wish);
        return new GiftOrder
        {
            Id = id,
            FirstName = firstName.Trim(),
            City = city,
            Wish = wish.Trim(),
            Category = ToyCatalog.Classify(wish),
            IsVisitor = isVisitor,
            CreatedAt = now,
        };
    }

    /// <summary>Rebuilds an order read back from storage, e.g. after a restart.</summary>
    public static GiftOrder Rehydrate(
        Guid id,
        string firstName,
        City city,
        string wish,
        ToyCategory category,
        bool isVisitor,
        DateTimeOffset createdAt,
        Stage stage,
        Stage? parkedFrom,
        int totalRetries,
        int reworkCount,
        DateTimeOffset? completedAt) => new()
        {
            Id = id,
            FirstName = firstName,
            City = city,
            Wish = wish,
            Category = category,
            IsVisitor = isVisitor,
            CreatedAt = createdAt,
            Stage = stage,
            ParkedFrom = parkedFrom,
            TotalRetries = totalRetries,
            ReworkCount = reworkCount,
            CompletedAt = completedAt,
        };

    public OrderView ToView(DateTimeOffset now) => new(
        Id,
        FirstName,
        PublicName.From(FirstName),
        City.Id,
        City.Name,
        City.CountryCode,
        Wish,
        Category.Key,
        Category.Label,
        Category.Emoji,
        IsVisitor,
        Stage,
        ParkedFrom,
        ElfName,
        Attempts,
        TotalRetries,
        ReworkCount,
        NotBefore is { } nb && nb > now ? Math.Round((nb - now).TotalSeconds, 1) : null,
        CreatedAt,
        CompletedAt);
}

/// <summary>Immutable copy of an order. <c>FirstName</c> and <c>Wish</c> are private to the sender;
/// public payloads use <see cref="OrderCard"/> instead.</summary>
public sealed record OrderView(
    Guid Id,
    string FirstName,
    string PublicName,
    string CityId,
    string CityName,
    string CountryCode,
    string Wish,
    string CategoryKey,
    string CategoryLabel,
    string Emoji,
    bool IsVisitor,
    Stage Stage,
    Stage? ParkedFrom,
    string? ElfName,
    int Attempts,
    int TotalRetries,
    int ReworkCount,
    double? RetryInSeconds,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt)
{
    public OrderCard ToCard() => new(
        Id, PublicName, CityName, CountryCode, CategoryKey, Emoji, IsVisitor, Stage, ParkedFrom, ElfName, Attempts, RetryInSeconds);
}

/// <summary>What everyone on the live floor sees for a gift: no name, no wish text.</summary>
public sealed record OrderCard(
    Guid Id,
    string PublicName,
    string City,
    string CountryCode,
    string CategoryKey,
    string Emoji,
    bool IsVisitor,
    Stage Stage,
    Stage? ParkedFrom,
    string? ElfName,
    int Attempts,
    double? RetryInSeconds);
