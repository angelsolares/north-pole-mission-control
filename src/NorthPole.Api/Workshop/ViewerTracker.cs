using NorthPole.Core.Workshop;

namespace NorthPole.Api.Workshop;

/// <summary>Counts live SignalR viewers so the floor can pause when nobody is watching.</summary>
public sealed class ViewerTracker(TimeProvider time)
{
    private readonly Lock _gate = new();
    private int _viewers;
    private DateTimeOffset _lastWatched = time.GetUtcNow();

    public int Viewers
    {
        get
        {
            lock (_gate)
            {
                return _viewers;
            }
        }
    }

    public void Connected()
    {
        lock (_gate)
        {
            _viewers++;
            _lastWatched = time.GetUtcNow();
        }
    }

    public void Disconnected()
    {
        lock (_gate)
        {
            _viewers = Math.Max(0, _viewers - 1);
            _lastWatched = time.GetUtcNow();
        }
    }

    public bool IsIdle(TimeSpan idleAfter)
    {
        lock (_gate)
        {
            var now = time.GetUtcNow();
            if (_viewers > 0)
            {
                _lastWatched = now;
                return false;
            }

            return now - _lastWatched > idleAfter;
        }
    }
}

/// <summary>The last few log lines, so a viewer who just connected sees recent activity right away.</summary>
public sealed class ActivityFeed
{
    private const int Capacity = 40;
    private readonly Lock _gate = new();
    private readonly LinkedList<WorkshopEvent> _events = [];

    public void Add(IEnumerable<WorkshopEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        lock (_gate)
        {
            foreach (var evt in events)
            {
                _events.AddLast(evt);
                if (_events.Count > Capacity)
                {
                    _events.RemoveFirst();
                }
            }
        }
    }

    public IReadOnlyList<WorkshopEvent> Recent()
    {
        lock (_gate)
        {
            return [.. _events];
        }
    }
}
