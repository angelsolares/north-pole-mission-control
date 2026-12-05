namespace NorthPole.Core.Workshop;

/// <summary>Events and changed orders produced since the last call to <see cref="WorkshopEngine.TakeChanges"/>.</summary>
public sealed record WorkshopChanges(IReadOnlyList<WorkshopEvent> Events, IReadOnlyList<OrderView> Orders)
{
    public bool IsEmpty => Events.Count == 0 && Orders.Count == 0;
}

/// <summary>
/// The workshop simulation: a pipeline of stations, each with a priority work queue, a few elves
/// that pull work from it, and a circuit breaker. Time and randomness are injected, so every
/// behaviour can be tested deterministically.
/// <para>
/// Thread-safe: every public member takes the same lock. The hosting layer calls <see cref="Tick"/>
/// a few times a second while HTTP requests call <see cref="Accept"/> and friends concurrently.
/// </para>
/// </summary>
public sealed class WorkshopEngine
{
    private const int RecentlyLoadedToKeep = 12;

    private static readonly string[] ElfNames =
    [
        "Tinsel", "Pip", "Juniper", "Bramble", "Clove", "Sprig", "Nutmeg",
        "Holly", "Fizz", "Marzipan", "Pepper", "Biscuit", "Snowdrop", "Twig",
    ];

    private static readonly string[] Snags =
    [
        "dropped a tiny screw", "ran out of glitter", "glued a part upside down",
        "tangled the ribbon", "lost the instructions", "sneezed on the paint",
    ];

    private readonly WorkshopOptions _options;
    private readonly TimeProvider _time;
    private readonly Random _random;
    private readonly Lock _gate = new();

    private readonly Dictionary<Stage, StationState> _stations;
    private readonly Dictionary<Guid, GiftOrder> _orders = [];
    private readonly Dictionary<Guid, DateTimeOffset> _parkedSince = [];
    private readonly Dictionary<Guid, double> _activeSeconds = [];
    private readonly LinkedList<GiftOrder> _recentlyLoaded = [];

    private readonly List<WorkshopEvent> _pendingEvents = [];
    private readonly Dictionary<Guid, GiftOrder> _dirty = [];

    private readonly Queue<(DateTimeOffset At, double CycleSeconds)> _completions = new();
    private readonly Queue<(DateTimeOffset At, bool Failed)> _outcomes = new();
    private readonly Queue<DateTimeOffset> _retries = new();

    private long _sequence;
    private int _loadedTotal;
    private double _utilization;
    private double _uptimeSeconds;
    private DateTimeOffset _lastTick;
    private DateTimeOffset? _stormEndsAt;
    private Stage? _outage;
    private DateTimeOffset _stormAvailableAt;

    public WorkshopEngine(WorkshopOptions options, TimeProvider time, Random random)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(random);

        var missing = Enum.GetValues<Stage>().Where(s => s.IsStation())
            .Except(options.Stations.Select(s => s.Stage)).ToList();
        if (missing.Count > 0)
        {
            throw new ArgumentException($"Missing station specs for: {string.Join(", ", missing)}.", nameof(options));
        }

        _options = options;
        _time = time;
        _random = random;

        var elfIndex = 0;
        _stations = options.Stations.ToDictionary(
            spec => spec.Stage,
            spec => new StationState(
                spec,
                [.. Enumerable.Range(0, spec.Elves).Select(_ => new Elf(ElfNames[elfIndex++ % ElfNames.Length]))],
                new CircuitBreaker(options.CircuitFailureThreshold, options.CircuitOpenDuration)));

        _lastTick = time.GetUtcNow();
        _stormAvailableAt = _lastTick;
    }

    /// <summary>Gifts on the floor or parked at the Help Desk.</summary>
    public int WorkInProgress
    {
        get
        {
            lock (_gate)
            {
                return _orders.Count;
            }
        }
    }

    /// <summary>Takes a new letter into the workshop at the Sorting station.</summary>
    public void Accept(GiftOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);
        lock (_gate)
        {
            if (order.Stage != Stage.Sorting || _orders.ContainsKey(order.Id))
            {
                throw new InvalidOperationException($"Order {order.Id} cannot be accepted.");
            }

            var now = _time.GetUtcNow();
            _orders[order.Id] = order;
            _activeSeconds[order.Id] = 0;
            Enqueue(order, Stage.Sorting, now);
            Emit(now, WorkshopEventKind.LetterReceived, order, Stage.Sorting, elf: null,
                $"✉️ New letter from {order.PublicLabel}: {order.Category.Emoji} {order.Category.Label}");
        }
    }

    /// <summary>Puts an order loaded from storage back where it was, e.g. after a restart.</summary>
    public void Restore(GiftOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);
        lock (_gate)
        {
            if (order.Stage == Stage.SleighLoaded || _orders.ContainsKey(order.Id))
            {
                return;
            }

            var now = _time.GetUtcNow();
            _orders[order.Id] = order;
            _activeSeconds[order.Id] = 0;
            if (order.Stage == Stage.HelpDesk)
            {
                order.ParkedFrom ??= Stage.Sorting;
                _parkedSince[order.Id] = now;
                return;
            }

            order.EnqueuedAt = now;
            _stations[order.Stage].Queue.Add(order);
        }
    }

    /// <summary>Seeds the all-time "loaded on the sleigh" counter, e.g. from the database at startup.</summary>
    public void SetLoadedTotal(int total)
    {
        lock (_gate)
        {
            _loadedTotal = total;
        }
    }

    /// <summary>Starts a blizzard. Returns false if one is already raging or the cool-down has not passed.</summary>
    public bool TryStartStorm()
    {
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            if (IsStorming(now) || now < _stormAvailableAt)
            {
                return false;
            }

            _stormEndsAt = now + _options.StormDuration;
            _stormAvailableAt = _stormEndsAt.Value + _options.StormCooldown;
            var stations = _stations.Keys.ToArray();
            _outage = stations[_random.Next(stations.Length)];
            Emit(now, WorkshopEventKind.StormStarted, order: null, _outage, elf: null,
                $"🌨️ A blizzard hit the North Pole and knocked out power at the {_stations[_outage.Value].Spec.Name}! Expect failures, retries and tripped breakers.");
            return true;
        }
    }

    /// <summary>Sends a parked gift back to the station where it failed. Returns false if it is not parked.</summary>
    public bool TryRescue(Guid orderId)
    {
        lock (_gate)
        {
            if (!_orders.TryGetValue(orderId, out var order) || order.Stage != Stage.HelpDesk)
            {
                return false;
            }

            Rescue(order, _time.GetUtcNow(), "🛟 A rescue elf");
            return true;
        }
    }

    public OrderView? FindOrder(Guid orderId)
    {
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            if (_orders.TryGetValue(orderId, out var order))
            {
                return order.ToView(now);
            }

            return _recentlyLoaded.FirstOrDefault(o => o.Id == orderId)?.ToView(now);
        }
    }

    /// <summary>Advances the simulation to the current time: finishes work, retries, assigns elves.</summary>
    public void Tick()
    {
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            var dt = Math.Clamp((now - _lastTick).TotalSeconds, 0, _options.MaxTickStep.TotalSeconds);
            _lastTick = now;
            _uptimeSeconds += dt;

            foreach (var id in _orders.Keys)
            {
                _activeSeconds[id] += dt;
            }

            if (_stormEndsAt is { } stormEnd && now >= stormEnd)
            {
                _stormEndsAt = null;
                _outage = null;
                Emit(now, WorkshopEventKind.StormEnded, order: null, stage: null, elf: null,
                    "☀️ The blizzard passed. The elves are catching up.");
            }

            foreach (var station in _stations.Values)
            {
                if (station.Breaker.Refresh(now))
                {
                    Emit(now, WorkshopEventKind.CircuitHalfOpen, order: null, station.Spec.Stage, elf: null,
                        $"🔌 {station.Spec.Name} is trying one gift to see if it has recovered.");
                }

                foreach (var elf in station.Elves.Where(e => e.Order is not null))
                {
                    elf.Remaining -= dt;
                    if (elf.Remaining <= 0)
                    {
                        Finish(station, elf, now);
                    }
                }
            }

            AutoRescue(now);

            foreach (var station in _stations.Values)
            {
                foreach (var elf in station.Elves.Where(e => e.Order is null))
                {
                    TryAssign(station, elf, now);
                }
            }

            var totalElves = _stations.Values.Sum(s => s.Elves.Length);
            var busyElves = _stations.Values.Sum(s => s.Elves.Count(e => e.Order is not null));
            var current = totalElves == 0 ? 0 : (double)busyElves / totalElves;
            _utilization += (current - _utilization) * Math.Min(1, dt / 10);
        }
    }

    /// <summary>Hands over everything that happened since the previous call, for persistence and broadcasting.</summary>
    public WorkshopChanges TakeChanges()
    {
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            var changes = new WorkshopChanges([.. _pendingEvents], [.. _dirty.Values.Select(o => o.ToView(now))]);
            _pendingEvents.Clear();
            _dirty.Clear();
            return changes;
        }
    }

    public WorkshopSnapshot Snapshot()
    {
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            PruneMetrics(now);

            var bottleneck = _stations.Values
                .Where(s => s.Queue.Count >= 3)
                .OrderByDescending(s => (double)s.Queue.Count / Math.Max(1, s.Elves.Length))
                .Select(s => (Stage?)s.Spec.Stage)
                .FirstOrDefault();

            var stations = _stations.Values
                .OrderBy(s => s.Spec.Stage)
                .Select(s => new StationView(
                    s.Spec.Stage,
                    s.Spec.Name,
                    s.Breaker.State,
                    s.Queue.Count,
                    s.Processed,
                    s.Spec.Stage == bottleneck,
                    [.. s.Elves.Select(e => new ElfView(e.Name, e.Order?.Id, e.Progress))]))
                .ToList();

            var orders = _orders.Values
                .OrderBy(o => o.EnqueuedAt)
                .Select(o => o.ToView(now).ToCard())
                .ToList();

            var windowSeconds = Math.Min(_options.MetricsWindow.TotalSeconds, Math.Max(30, _uptimeSeconds));
            var failures = _outcomes.Count(o => o.Failed);

            var metrics = new WorkshopMetrics(
                InProgress: _orders.Count - _parkedSince.Count,
                LoadedTotal: _loadedTotal,
                ThroughputPerMinute: Math.Round(_completions.Count / windowSeconds * 60, 1),
                AverageCycleSeconds: _completions.Count == 0 ? 0 : Math.Round(_completions.Average(c => c.CycleSeconds), 1),
                FailureRatePercent: _outcomes.Count == 0 ? 0 : Math.Round(100.0 * failures / _outcomes.Count, 1),
                RetriesInWindow: _retries.Count,
                HelpDesk: _parkedSince.Count,
                UtilizationPercent: Math.Round(_utilization * 100, 0));

            return new WorkshopSnapshot(
                now,
                new StormView(IsStorming(now), _stormEndsAt, _stormAvailableAt > now ? _stormAvailableAt : null, _outage),
                stations,
                orders,
                [.. _recentlyLoaded.Select(o => o.ToView(now).ToCard())],
                metrics);
        }
    }

    private bool IsStorming(DateTimeOffset now) => _stormEndsAt is { } end && now < end;

    private void TryAssign(StationState station, Elf elf, DateTimeOffset now)
    {
        GiftOrder? next = null;
        foreach (var candidate in station.Queue)
        {
            if (candidate.NotBefore is { } notBefore && notBefore > now)
            {
                continue; // still backing off
            }

            if (next is null || HasPriorityOver(candidate, next))
            {
                next = candidate;
            }
        }

        if (next is null || !station.Breaker.TryAcquire(now))
        {
            return;
        }

        station.Queue.Remove(next);
        var spec = station.Spec;
        var duration = spec.MinSeconds + (_random.NextDouble() * (spec.MaxSeconds - spec.MinSeconds));
        if (IsStorming(now))
        {
            duration *= _options.StormSlowdown;
        }

        elf.Order = next;
        elf.Duration = duration;
        elf.Remaining = duration;
        next.ElfName = elf.Name;
        next.NotBefore = null;
    }

    /// <summary>Visitors first, then first come, first served.</summary>
    private static bool HasPriorityOver(GiftOrder a, GiftOrder b) =>
        a.IsVisitor != b.IsVisitor ? a.IsVisitor : a.EnqueuedAt < b.EnqueuedAt;

    private void Finish(StationState station, Elf elf, DateTimeOffset now)
    {
        var order = elf.Order!;
        elf.Order = null;
        elf.Remaining = 0;
        order.ElfName = null;

        var spec = station.Spec;
        var failureRate = !IsStorming(now) ? spec.FailureRate
            : spec.Stage == _outage ? _options.StormOutageFailureRate
            : spec.FailureRate * _options.StormFailureMultiplier;
        if (_random.NextDouble() < failureRate)
        {
            Fail(station, elf, order, now);
            return;
        }

        _outcomes.Enqueue((now, false));
        station.Processed++;
        if (station.Breaker.RecordSuccess())
        {
            Emit(now, WorkshopEventKind.CircuitClosed, order: null, spec.Stage, elf: null,
                $"✅ {spec.Name} recovered and is back to full speed.");
        }

        if (spec.Stage == Stage.QualityCheck && _random.NextDouble() < _options.QualityReworkRate)
        {
            order.ReworkCount++;
            Emit(now, WorkshopEventKind.ReworkRequested, order, spec.Stage, elf.Name,
                $"🔍 {elf.Name} found a wobbly part on the {order.Category.Emoji} for {order.PublicLabel}. Back to the Assembly Line.");
            Enqueue(order, Stage.Build, now);
            return;
        }

        var next = spec.Stage.Next();
        if (next == Stage.SleighLoaded)
        {
            Load(order, now);
            return;
        }

        Emit(now, WorkshopEventKind.TaskCompleted, order, spec.Stage, elf.Name, CompletedMessage(spec.Stage, elf.Name, order));
        Enqueue(order, next, now);
    }

    private static string CompletedMessage(Stage stage, string elf, GiftOrder order) => stage switch
    {
        Stage.Sorting => $"{elf} sorted the letter from {order.PublicLabel}",
        Stage.Design => $"{elf} designed the {order.Category.Emoji} for {order.PublicLabel}",
        Stage.Build => $"{elf} built the {order.Category.Emoji} for {order.PublicLabel}",
        Stage.Paint => $"{elf} painted the {order.Category.Emoji} for {order.PublicLabel}",
        Stage.Wrap => $"{elf} wrapped the {order.Category.Emoji} for {order.PublicLabel}",
        _ => $"{elf} finished the {order.Category.Emoji} for {order.PublicLabel}",
    };

    private void Fail(StationState station, Elf elf, GiftOrder order, DateTimeOffset now)
    {
        var spec = station.Spec;
        _outcomes.Enqueue((now, true));
        order.Attempts++;

        if (station.Breaker.RecordFailure(now))
        {
            Emit(now, WorkshopEventKind.CircuitOpened, order: null, spec.Stage, elf: null,
                $"⚡ {spec.Name} tripped its circuit breaker. No new work for {_options.CircuitOpenDuration.TotalSeconds:0}s.");
        }

        var snag = IsStorming(now) ? "lost power in the blizzard" : Snags[_random.Next(Snags.Length)];

        if (order.Attempts >= _options.MaxAttempts)
        {
            order.ParkedFrom = spec.Stage;
            order.Stage = Stage.HelpDesk;
            order.NotBefore = null;
            _parkedSince[order.Id] = now;
            MarkDirty(order);
            Emit(now, WorkshopEventKind.SentToHelpDesk, order, spec.Stage, elf.Name,
                $"🧯 {elf.Name} {snag} again. The {order.Category.Emoji} for {order.PublicLabel} went to the Help Desk after {order.Attempts} tries.");
            return;
        }

        var delay = _options.BackoffBaseSeconds * Math.Pow(2, order.Attempts - 1) * (0.8 + (_random.NextDouble() * 0.4));
        order.NotBefore = now.AddSeconds(delay);
        order.TotalRetries++;
        _retries.Enqueue(now);
        station.Queue.Add(order);
        MarkDirty(order);
        Emit(now, WorkshopEventKind.TaskFailed, order, spec.Stage, elf.Name,
            $"💥 {elf.Name} {snag} on the {order.Category.Emoji} for {order.PublicLabel}. Retry {order.Attempts}/{_options.MaxAttempts - 1} in {delay:0.0}s.");
    }

    private void Load(GiftOrder order, DateTimeOffset now)
    {
        order.Stage = Stage.SleighLoaded;
        order.CompletedAt = now;
        _orders.Remove(order.Id);
        _activeSeconds.Remove(order.Id, out var cycleSeconds);

        _recentlyLoaded.AddFirst(order);
        while (_recentlyLoaded.Count > RecentlyLoadedToKeep)
        {
            _recentlyLoaded.RemoveLast();
        }

        _loadedTotal++;
        _completions.Enqueue((now, cycleSeconds));
        MarkDirty(order);
        Emit(now, WorkshopEventKind.LoadedOnSleigh, order, Stage.QualityCheck, elf: null,
            $"🛷 The {order.Category.Emoji} for {order.PublicLabel} is on the sleigh!");
    }

    private void AutoRescue(DateTimeOffset now)
    {
        var due = _parkedSince
            .Where(p => now - p.Value >= _options.HelpDeskAutoRescueAfter)
            .Select(p => _orders[p.Key])
            .ToList();

        foreach (var order in due)
        {
            Rescue(order, now, "🧑‍🎄 The Head Elf");
        }
    }

    private void Rescue(GiftOrder order, DateTimeOffset now, string rescuer)
    {
        _parkedSince.Remove(order.Id);
        var station = order.ParkedFrom ?? Stage.Sorting;
        order.ParkedFrom = null;
        Enqueue(order, station, now);
        Emit(now, WorkshopEventKind.Rescued, order, station, elf: null,
            $"{rescuer} got the {order.Category.Emoji} for {order.PublicLabel} moving again.");
    }

    private void Enqueue(GiftOrder order, Stage stage, DateTimeOffset now)
    {
        order.Stage = stage;
        order.Attempts = 0;
        order.NotBefore = null;
        order.EnqueuedAt = now;
        _stations[stage].Queue.Add(order);
        MarkDirty(order);
    }

    private void MarkDirty(GiftOrder order) => _dirty[order.Id] = order;

    private void Emit(DateTimeOffset now, WorkshopEventKind kind, GiftOrder? order, Stage? stage, string? elf, string message) =>
        _pendingEvents.Add(new WorkshopEvent(++_sequence, now, kind, order?.Id, stage, elf, message));

    private void PruneMetrics(DateTimeOffset now)
    {
        var cutoff = now - _options.MetricsWindow;
        while (_completions.TryPeek(out var c) && c.At < cutoff)
        {
            _completions.Dequeue();
        }

        while (_outcomes.TryPeek(out var o) && o.At < cutoff)
        {
            _outcomes.Dequeue();
        }

        while (_retries.TryPeek(out var r) && r < cutoff)
        {
            _retries.Dequeue();
        }
    }

    private sealed class StationState(StationSpec spec, Elf[] elves, CircuitBreaker breaker)
    {
        public StationSpec Spec { get; } = spec;
        public Elf[] Elves { get; } = elves;
        public CircuitBreaker Breaker { get; } = breaker;
        public List<GiftOrder> Queue { get; } = [];
        public int Processed { get; set; }
    }

    private sealed class Elf(string name)
    {
        public string Name { get; } = name;
        public GiftOrder? Order { get; set; }
        public double Duration { get; set; }
        public double Remaining { get; set; }

        public double Progress =>
            Order is null || Duration <= 0 ? 0 : Math.Round(Math.Clamp(1 - (Remaining / Duration), 0, 1), 2);
    }
}
