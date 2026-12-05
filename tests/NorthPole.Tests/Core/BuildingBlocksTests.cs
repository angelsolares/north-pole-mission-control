using NorthPole.Core.Catalog;
using NorthPole.Core.Workshop;

namespace NorthPole.Tests.Core;

public sealed class CircuitBreakerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Opens_after_the_threshold_of_consecutive_failures()
    {
        var breaker = new CircuitBreaker(failureThreshold: 3, TimeSpan.FromSeconds(5));

        Assert.False(breaker.RecordFailure(T0));
        Assert.False(breaker.RecordFailure(T0));
        Assert.True(breaker.RecordFailure(T0));
        Assert.Equal(CircuitState.Open, breaker.State);
        Assert.False(breaker.TryAcquire(T0.AddSeconds(4)));
    }

    [Fact]
    public void A_success_resets_the_failure_count()
    {
        var breaker = new CircuitBreaker(failureThreshold: 2, TimeSpan.FromSeconds(5));

        breaker.RecordFailure(T0);
        breaker.RecordSuccess();
        Assert.False(breaker.RecordFailure(T0));
        Assert.Equal(CircuitState.Closed, breaker.State);
    }

    [Fact]
    public void Half_open_allows_a_single_trial_and_closes_on_success()
    {
        var breaker = new CircuitBreaker(failureThreshold: 1, TimeSpan.FromSeconds(5));
        breaker.RecordFailure(T0);

        var later = T0.AddSeconds(5);
        Assert.True(breaker.TryAcquire(later));
        Assert.Equal(CircuitState.HalfOpen, breaker.State);
        Assert.False(breaker.TryAcquire(later)); // only one trial in flight

        Assert.True(breaker.RecordSuccess());
        Assert.Equal(CircuitState.Closed, breaker.State);
    }

    [Fact]
    public void A_failed_trial_reopens_the_circuit()
    {
        var breaker = new CircuitBreaker(failureThreshold: 3, TimeSpan.FromSeconds(5));
        for (var i = 0; i < 3; i++)
        {
            breaker.RecordFailure(T0);
        }

        var later = T0.AddSeconds(6);
        Assert.True(breaker.TryAcquire(later));
        Assert.True(breaker.RecordFailure(later));
        Assert.Equal(CircuitState.Open, breaker.State);
    }
}

public sealed class CatalogTests
{
    [Theory]
    [InlineData("a red bike with a bell", "bike")]
    [InlineData("una bici roja", "bike")]
    [InlineData("A LEGO castle", "blocks")]
    [InlineData("Una muñeca con vestido", "doll")]
    [InlineData("BALÓN de fútbol", "ball")]
    [InlineData("un dinosaurio que ruja", "dino")]
    [InlineData("something that makes my mom smile", "surprise")]
    public void Wishes_are_classified_in_English_and_Spanish(string wish, string expectedKey) =>
        Assert.Equal(expectedKey, ToyCatalog.Classify(wish).Key);

    [Fact]
    public void Keywords_match_whole_words_only() =>
        Assert.Equal("surprise", ToyCatalog.Classify("carpet").Key); // contains "car"

    [Theory]
    [InlineData("Sofia", true)]
    [InlineData("José María", true)]
    [InlineData("O'Brien", true)]
    [InlineData("", false)]
    [InlineData("<script>", false)]
    [InlineData("1234", false)]
    [InlineData("Averyveryveryverylongfirstnamex", false)]
    public void First_names_are_validated(string name, bool valid) =>
        Assert.Equal(valid, PublicName.IsValid(name));

    [Fact]
    public void Public_name_is_only_the_initial() =>
        Assert.Equal("S.", PublicName.From("  sofia "));

    [Fact]
    public void Every_city_has_valid_coordinates_and_a_unique_id()
    {
        Assert.All(CityCatalog.All, c =>
        {
            Assert.InRange(c.Latitude, -90, 90);
            Assert.InRange(c.Longitude, -180, 180);
            Assert.Equal(2, c.CountryCode.Length);
        });
        Assert.Equal(CityCatalog.All.Count, CityCatalog.All.Select(c => c.Id).Distinct().Count());
    }
}
