using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Data.Sqlite;
using NorthPole.Api.Endpoints;
using NorthPole.Api.Workshop;

namespace NorthPole.Tests.Api;

/// <summary>Runs the real app in memory against a throw-away SQLite file.</summary>
public sealed class NorthPoleFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"northpole-test-{Guid.NewGuid():N}.db");

    public int LettersPerMinute { get; init; } = 1_000;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("Database:ConnectionString", $"Data Source={_databasePath}");
        builder.UseSetting("Workshop:SimulatedLetters", "false");
        builder.UseSetting("RateLimits:LettersPerMinute", LettersPerMinute.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimits:StormsPerMinute", "1000");
        builder.UseSetting("RateLimits:RescuesPerMinute", "1000");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        try
        {
            File.Delete(_databasePath);
        }
        catch (IOException)
        {
            // Best effort: the OS temp folder is cleaned up eventually anyway.
        }
    }
}

public sealed class ApiTests(NorthPoleFactory factory) : IClassFixture<NorthPoleFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_endpoint_reports_a_healthy_database()
    {
        var response = await _client.GetAsync(new Uri("/health", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Cities_are_listed()
    {
        var cities = await _client.GetFromJsonAsync<List<CityDto>>("/api/cities", Json);
        Assert.Contains(cities!, c => c.Id == "el-paso");
    }

    [Fact]
    public async Task A_letter_can_be_sent_and_tracked_with_its_secret_code()
    {
        var response = await _client.PostAsJsonAsync("/api/letters", new SendLetterRequest("Angel", "el-paso", "una bici roja"), Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var receipt = await response.Content.ReadFromJsonAsync<LetterReceipt>(Json);
        Assert.Equal("A.", receipt!.PublicName);
        Assert.Equal("Bicycle", receipt.Category);

        var status = await _client.GetFromJsonAsync<LetterStatus>($"/api/letters/{receipt.TrackingCode}", Json);
        Assert.Equal("Angel", status!.FirstName);
        Assert.Equal("una bici roja", status.Wish);
        Assert.Equal(receipt.OrderId, status.OrderId);
    }

    [Fact]
    public async Task Invalid_letters_get_field_level_validation_errors()
    {
        var response = await _client.PostAsJsonAsync("/api/letters", new SendLetterRequest("<b>", "atlantis", "x"), Json);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = problem.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("firstName", out _));
        Assert.True(errors.TryGetProperty("cityId", out _));
        Assert.True(errors.TryGetProperty("wish", out _));
    }

    [Fact]
    public async Task Unknown_tracking_codes_and_api_routes_return_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(new Uri("/api/letters/not-a-real-code", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(new Uri("/api/does-not-exist", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task A_second_storm_is_rejected_while_the_first_is_raging()
    {
        using var first = await _client.PostAsync(new Uri("/api/workshop/storm", UriKind.Relative), null);
        using var second = await _client.PostAsync(new Uri("/api/workshop/storm", UriKind.Relative), null);

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Rescuing_a_gift_that_is_not_parked_is_a_conflict()
    {
        var response = await _client.PostAsJsonAsync("/api/letters", new SendLetterRequest("Mia", "lima", "a puzzle"), Json);
        var receipt = await response.Content.ReadFromJsonAsync<LetterReceipt>(Json);

        using var rescue = await _client.PostAsync(new Uri($"/api/workshop/help-desk/{receipt!.OrderId}/rescue", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.Conflict, rescue.StatusCode);
    }

    [Fact]
    public async Task Live_hub_pushes_the_workshop_state_on_connect()
    {
        var frame = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, WorkshopHub.Route.TrimStart('/')), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
            })
            .Build();
        connection.On<JsonElement>("Frame", f => frame.TrySetResult(f));

        await connection.StartAsync();
        var received = await frame.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(6, received.GetProperty("snapshot").GetProperty("stations").GetArrayLength());
    }
}

public sealed class RateLimitTests
{
    [Fact]
    public async Task Letters_are_rate_limited_per_client()
    {
        await using var factory = new NorthPoleFactory { LettersPerMinute = 2 };
        using var client = factory.CreateClient();
        var letter = new SendLetterRequest("Leo", "paris", "a train set");

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
        {
            using var response = await client.PostAsJsonAsync("/api/letters", letter);
            statuses.Add(response.StatusCode);
        }

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Created, HttpStatusCode.TooManyRequests], statuses);
    }
}
