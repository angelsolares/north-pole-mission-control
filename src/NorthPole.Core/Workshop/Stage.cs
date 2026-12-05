namespace NorthPole.Core.Workshop;

/// <summary>
/// Where a gift order is in the workshop. The first six values are stations,
/// processed in order; the last two are terminal or parked states.
/// </summary>
public enum Stage
{
    Sorting,
    Design,
    Build,
    Paint,
    Wrap,
    QualityCheck,

    /// <summary>Done: the gift passed quality check and is on the sleigh.</summary>
    SleighLoaded,

    /// <summary>Dead-letter queue: the gift failed too many times and needs a rescue.</summary>
    HelpDesk,
}

public static class StageExtensions
{
    public static bool IsStation(this Stage stage) => stage <= Stage.QualityCheck;

    public static Stage Next(this Stage stage) => stage switch
    {
        Stage.QualityCheck => Stage.SleighLoaded,
        _ when stage.IsStation() => stage + 1,
        _ => throw new InvalidOperationException($"{stage} has no next stage."),
    };
}
