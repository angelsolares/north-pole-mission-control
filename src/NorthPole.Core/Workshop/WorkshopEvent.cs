namespace NorthPole.Core.Workshop;

public enum WorkshopEventKind
{
    LetterReceived,
    TaskCompleted,
    TaskFailed,
    SentToHelpDesk,
    Rescued,
    ReworkRequested,
    LoadedOnSleigh,
    CircuitOpened,
    CircuitHalfOpen,
    CircuitClosed,
    StormStarted,
    StormEnded,
}

/// <summary>One line of the workshop's audit log. <c>Message</c> only uses public information.</summary>
public sealed record WorkshopEvent(
    long Sequence,
    DateTimeOffset At,
    WorkshopEventKind Kind,
    Guid? OrderId,
    Stage? Stage,
    string? Elf,
    string Message);
