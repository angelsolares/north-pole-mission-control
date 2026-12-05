namespace NorthPole.Core.Workshop;

/// <summary>Everything the live floor needs to draw one frame. Safe to broadcast to anyone.</summary>
public sealed record WorkshopSnapshot(
    DateTimeOffset At,
    StormView Storm,
    IReadOnlyList<StationView> Stations,
    IReadOnlyList<OrderCard> Orders,
    IReadOnlyList<OrderCard> RecentlyLoaded,
    WorkshopMetrics Metrics);

/// <summary><c>Outage</c> is the station that lost power during the current storm.</summary>
public sealed record StormView(bool Active, DateTimeOffset? EndsAt, DateTimeOffset? AvailableAt, Stage? Outage);

public sealed record StationView(
    Stage Stage,
    string Name,
    CircuitState Circuit,
    int Queued,
    int Processed,
    bool IsBottleneck,
    IReadOnlyList<ElfView> Elves);

/// <summary><c>Progress</c> runs from 0 to 1 while the elf works on <c>OrderId</c>.</summary>
public sealed record ElfView(string Name, Guid? OrderId, double Progress);

public sealed record WorkshopMetrics(
    int InProgress,
    int LoadedTotal,
    double ThroughputPerMinute,
    double AverageCycleSeconds,
    double FailureRatePercent,
    int RetriesInWindow,
    int HelpDesk,
    double UtilizationPercent);
