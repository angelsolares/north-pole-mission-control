namespace NorthPole.Core.Workshop;

public enum CircuitState
{
    /// <summary>Healthy: elves take work normally.</summary>
    Closed,

    /// <summary>Tripped: the station takes no new work until the cool-down ends.</summary>
    Open,

    /// <summary>Probing: one trial task is allowed; success closes the circuit, failure re-opens it.</summary>
    HalfOpen,
}

/// <summary>
/// Classic circuit breaker, one per station. It stops a failing station from burning through
/// every queued gift's retry budget while it is unhealthy.
/// </summary>
public sealed class CircuitBreaker(int failureThreshold, TimeSpan openDuration)
{
    private int _consecutiveFailures;
    private DateTimeOffset _openUntil;
    private bool _trialInFlight;

    public CircuitState State { get; private set; } = CircuitState.Closed;

    /// <summary>Moves an expired Open circuit to HalfOpen. Returns true when that happens.</summary>
    public bool Refresh(DateTimeOffset now)
    {
        if (State != CircuitState.Open || now < _openUntil)
        {
            return false;
        }

        State = CircuitState.HalfOpen;
        _trialInFlight = false;
        return true;
    }

    /// <summary>Asks permission to start a task. In HalfOpen only one trial task runs at a time.</summary>
    public bool TryAcquire(DateTimeOffset now)
    {
        Refresh(now);
        switch (State)
        {
            case CircuitState.Closed:
                return true;
            case CircuitState.HalfOpen when !_trialInFlight:
                _trialInFlight = true;
                return true;
            default:
                return false;
        }
    }

    /// <summary>Records a finished task. Returns true when this closes a HalfOpen circuit.</summary>
    public bool RecordSuccess()
    {
        _consecutiveFailures = 0;
        if (State != CircuitState.HalfOpen)
        {
            return false;
        }

        State = CircuitState.Closed;
        _trialInFlight = false;
        return true;
    }

    /// <summary>Records a failed task. Returns true when this trips the circuit open.</summary>
    public bool RecordFailure(DateTimeOffset now)
    {
        if (State == CircuitState.Open)
        {
            return false;
        }

        _consecutiveFailures++;
        if (State != CircuitState.HalfOpen && _consecutiveFailures < failureThreshold)
        {
            return false;
        }

        State = CircuitState.Open;
        _openUntil = now + openDuration;
        _consecutiveFailures = 0;
        _trialInFlight = false;
        return true;
    }
}
