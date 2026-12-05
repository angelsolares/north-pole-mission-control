using Microsoft.Extensions.Time.Testing;
using NorthPole.Core.Catalog;
using NorthPole.Core.Workshop;

namespace NorthPole.Tests.Core;

public sealed class WorkshopEngineTests
{
    private static readonly City Lima = CityCatalog.Find("lima")!;

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));

    /// <summary>One elf per station, every task takes exactly one second.</summary>
    private static WorkshopOptions Options(Stage? failingStation = null, int circuitThreshold = 100) => new()
    {
        Stations =
        [
            .. Enum.GetValues<Stage>()
                .Where(s => s.IsStation())
                .Select(s => new StationSpec(s, s.ToString(), Elves: 1, MinSeconds: 1, MaxSeconds: 1, FailureRate: s == failingStation ? 1.0 : 0.0)),
        ],
        QualityReworkRate = 0,
        CircuitFailureThreshold = circuitThreshold,
    };

    private WorkshopEngine Engine(WorkshopOptions options) => new(options, _time, new Random(42));

    private GiftOrder Letter(string name = "Sofia", bool visitor = false) =>
        GiftOrder.FromLetter(Guid.NewGuid(), name, Lima, "a red bike", visitor, _time.GetUtcNow());

    private void Run(WorkshopEngine engine, double seconds, double step = 0.25)
    {
        for (var elapsed = 0.0; elapsed < seconds; elapsed += step)
        {
            _time.Advance(TimeSpan.FromSeconds(step));
            engine.Tick();
        }
    }

    [Fact]
    public void Gift_flows_through_every_station_onto_the_sleigh()
    {
        var engine = Engine(Options());
        var order = Letter();
        engine.Accept(order);

        Run(engine, 8);

        var view = engine.FindOrder(order.Id);
        Assert.NotNull(view);
        Assert.Equal(Stage.SleighLoaded, view.Stage);
        Assert.NotNull(view.CompletedAt);

        var changes = engine.TakeChanges();
        Assert.Contains(changes.Events, e => e.Kind == WorkshopEventKind.LoadedOnSleigh && e.OrderId == order.Id);
        Assert.Equal(1, engine.Snapshot().Metrics.LoadedTotal);
        Assert.Equal(0, engine.WorkInProgress);
    }

    [Fact]
    public void Visitor_letters_jump_ahead_of_simulated_ones()
    {
        var engine = Engine(Options());
        var simulated = Enumerable.Range(0, 3).Select(_ => Letter()).ToList();
        simulated.ForEach(engine.Accept);
        var visitor = Letter("Angel", visitor: true);
        engine.Accept(visitor);

        Run(engine, 0.25);

        var sorting = engine.Snapshot().Stations.Single(s => s.Stage == Stage.Sorting);
        Assert.Equal(visitor.Id, sorting.Elves.Single().OrderId);
    }

    [Fact]
    public void Failed_task_is_retried_after_an_exponential_backoff()
    {
        var engine = Engine(Options(failingStation: Stage.Sorting));
        var order = Letter();
        engine.Accept(order);

        Run(engine, 1.25); // first attempt fails after 1s

        var view = engine.FindOrder(order.Id)!;
        Assert.Equal(Stage.Sorting, view.Stage);
        Assert.Equal(1, view.Attempts);
        Assert.InRange(view.RetryInSeconds!.Value, 0.5, 1.8); // 1.5s base, ±20% jitter, minus time already waited
        Assert.Null(engine.Snapshot().Stations.Single(s => s.Stage == Stage.Sorting).Elves.Single().OrderId);
        Assert.Contains(engine.TakeChanges().Events, e => e.Kind == WorkshopEventKind.TaskFailed);
    }

    [Fact]
    public void Gift_that_keeps_failing_is_parked_at_the_help_desk_and_can_be_rescued()
    {
        var engine = Engine(Options(failingStation: Stage.Design));
        var order = Letter();
        engine.Accept(order);

        Run(engine, 15);

        var parked = engine.FindOrder(order.Id)!;
        Assert.Equal(Stage.HelpDesk, parked.Stage);
        Assert.Equal(Stage.Design, parked.ParkedFrom);
        Assert.Equal(1, engine.Snapshot().Metrics.HelpDesk);

        Assert.True(engine.TryRescue(order.Id));
        Assert.Equal(Stage.Design, engine.FindOrder(order.Id)!.Stage);
        Assert.False(engine.TryRescue(order.Id)); // no longer parked
    }

    [Fact]
    public void Head_elf_rescues_parked_gifts_automatically()
    {
        var engine = Engine(Options(failingStation: Stage.Sorting));
        engine.Accept(Letter());

        Run(engine, 60);

        Assert.Contains(engine.TakeChanges().Events, e => e.Kind == WorkshopEventKind.Rescued);
    }

    [Fact]
    public void Circuit_breaker_opens_after_consecutive_failures_and_blocks_new_work()
    {
        var engine = Engine(Options(failingStation: Stage.Sorting, circuitThreshold: 3));
        for (var i = 0; i < 5; i++)
        {
            engine.Accept(Letter());
        }

        Run(engine, 3.1);

        var sorting = engine.Snapshot().Stations.Single(s => s.Stage == Stage.Sorting);
        Assert.Equal(CircuitState.Open, sorting.Circuit);
        Assert.Null(sorting.Elves.Single().OrderId);
        Assert.Contains(engine.TakeChanges().Events, e => e.Kind == WorkshopEventKind.CircuitOpened);
    }

    [Fact]
    public void Storm_knocks_out_one_station_and_respects_its_cooldown()
    {
        var options = Options();
        var engine = Engine(options);

        Assert.True(engine.TryStartStorm());
        var storm = engine.Snapshot().Storm;
        Assert.True(storm.Active);
        Assert.NotNull(storm.Outage);
        Assert.False(engine.TryStartStorm());

        Run(engine, (options.StormDuration + options.StormCooldown).TotalSeconds + 1, step: 1);

        Assert.False(engine.Snapshot().Storm.Active);
        Assert.True(engine.TryStartStorm());
    }

    [Fact]
    public void Restored_order_resumes_from_its_saved_station()
    {
        var engine = Engine(Options());
        var restored = GiftOrder.Rehydrate(
            Guid.NewGuid(), "Leo", Lima, "a train", ToyCatalog.Find("train"), isVisitor: false,
            _time.GetUtcNow(), Stage.Paint, parkedFrom: null, totalRetries: 0, reworkCount: 0, completedAt: null);

        engine.Restore(restored);
        Assert.Equal(Stage.Paint, engine.Snapshot().Orders.Single().Stage);

        Run(engine, 4);
        Assert.Equal(Stage.SleighLoaded, engine.FindOrder(restored.Id)!.Stage);
    }

    [Fact]
    public void Changes_are_handed_over_exactly_once()
    {
        var engine = Engine(Options());
        engine.Accept(Letter());

        var first = engine.TakeChanges();
        Assert.Single(first.Events);
        Assert.Single(first.Orders);
        Assert.True(engine.TakeChanges().IsEmpty);
    }

    [Fact]
    public void Public_snapshot_never_exposes_names_or_wishes()
    {
        var engine = Engine(Options());
        engine.Accept(GiftOrder.FromLetter(Guid.NewGuid(), "Valentina", Lima, "a secret wish", isVisitor: true, _time.GetUtcNow()));
        Run(engine, 0.5);

        var card = engine.Snapshot().Orders.Single();
        Assert.Equal("V.", card.PublicName);
        Assert.DoesNotContain(engine.TakeChanges().Events, e => e.Message.Contains("Valentina", StringComparison.Ordinal));
    }
}
