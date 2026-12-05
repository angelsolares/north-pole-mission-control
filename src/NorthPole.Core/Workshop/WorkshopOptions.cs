namespace NorthPole.Core.Workshop;

/// <summary>How one station behaves: how many elves work there, how long a task takes, how often it fails.</summary>
public sealed record StationSpec(
    Stage Stage,
    string Name,
    int Elves,
    double MinSeconds,
    double MaxSeconds,
    double FailureRate);

/// <summary>Tunable knobs for the workshop simulation. Defaults are sized so a visitor's gift
/// crosses the whole floor in roughly half a minute.</summary>
public sealed class WorkshopOptions
{
    public IReadOnlyList<StationSpec> Stations { get; init; } =
    [
        new(Stage.Sorting, "Letter Sorting", Elves: 1, MinSeconds: 1.5, MaxSeconds: 3.0, FailureRate: 0.01),
        new(Stage.Design, "Design Studio", Elves: 2, MinSeconds: 3.0, MaxSeconds: 5.0, FailureRate: 0.02),
        new(Stage.Build, "Assembly Line", Elves: 3, MinSeconds: 4.0, MaxSeconds: 7.0, FailureRate: 0.04),
        new(Stage.Paint, "Paint Shop", Elves: 2, MinSeconds: 3.0, MaxSeconds: 5.0, FailureRate: 0.03),
        new(Stage.Wrap, "Wrapping", Elves: 2, MinSeconds: 2.0, MaxSeconds: 4.0, FailureRate: 0.02),
        new(Stage.QualityCheck, "Quality Check", Elves: 1, MinSeconds: 1.5, MaxSeconds: 3.0, FailureRate: 0.01),
    ];

    /// <summary>Failures allowed at one station before the gift goes to the Help Desk.</summary>
    public int MaxAttempts { get; init; } = 3;

    /// <summary>First retry delay; each further retry doubles it (exponential backoff with jitter).</summary>
    public double BackoffBaseSeconds { get; init; } = 1.5;

    /// <summary>Chance that Quality Check sends a gift back to the Assembly Line for rework.</summary>
    public double QualityReworkRate { get; init; } = 0.06;

    /// <summary>Consecutive failures that trip a station's circuit breaker.</summary>
    public int CircuitFailureThreshold { get; init; } = 3;

    public TimeSpan CircuitOpenDuration { get; init; } = TimeSpan.FromSeconds(8);

    public TimeSpan StormDuration { get; init; } = TimeSpan.FromSeconds(25);

    public TimeSpan StormCooldown { get; init; } = TimeSpan.FromSeconds(45);

    /// <summary>During a storm, failure rates are multiplied by this.</summary>
    public double StormFailureMultiplier { get; init; } = 4;

    /// <summary>During a storm one random station loses power and fails this often (a partial outage).</summary>
    public double StormOutageFailureRate { get; init; } = 0.9;

    /// <summary>During a storm, tasks take this many times longer.</summary>
    public double StormSlowdown { get; init; } = 1.6;

    /// <summary>The head elf rescues parked gifts on their own after this long.</summary>
    public TimeSpan HelpDeskAutoRescueAfter { get; init; } = TimeSpan.FromSeconds(40);

    /// <summary>Largest time step one tick may simulate, so a paused workshop does not jump ahead.</summary>
    public TimeSpan MaxTickStep { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>Window used for throughput, failure rate and retry metrics.</summary>
    public TimeSpan MetricsWindow { get; init; } = TimeSpan.FromMinutes(5);
}
