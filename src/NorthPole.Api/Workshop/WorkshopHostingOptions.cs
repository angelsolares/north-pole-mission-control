namespace NorthPole.Api.Workshop;

public sealed class WorkshopHostingOptions
{
    public const string Section = "Workshop";

    /// <summary>Generate background letters so the floor is never empty.</summary>
    public bool SimulatedLetters { get; set; } = true;

    public double MinSecondsBetweenLetters { get; set; } = 2.5;
    public double MaxSecondsBetweenLetters { get; set; } = 5;

    /// <summary>Simulated letters stop while this many gifts are already on the floor.</summary>
    public int MaxWorkInProgress { get; set; } = 40;

    public int TickMilliseconds { get; set; } = 200;
    public int BroadcastMilliseconds { get; set; } = 500;

    /// <summary>The floor pauses when nobody has been watching for this long (saves CPU on cheap hosting).</summary>
    public int IdleAfterSeconds { get; set; } = 60;

    public int PersistBatchMilliseconds { get; set; } = 1000;

    /// <summary>Simulated orders and all events are deleted after this many hours.</summary>
    public int RetentionHours { get; set; } = 24;

    /// <summary>Visitor letters (which contain what people typed) are deleted after this many days.</summary>
    public int VisitorRetentionDays { get; set; } = 7;
}

public sealed class RateLimitOptions
{
    public const string Section = "RateLimits";

    public int LettersPerMinute { get; set; } = 5;
    public int StormsPerMinute { get; set; } = 2;
    public int RescuesPerMinute { get; set; } = 10;
}
