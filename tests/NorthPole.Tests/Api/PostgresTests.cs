using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using NorthPole.Api.Endpoints;

namespace NorthPole.Tests.Api;

/// <summary>Runs only when NORTHPOLE_TEST_POSTGRES holds a connection string (CI provides one).</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public const string Variable = "NORTHPOLE_TEST_POSTGRES";

    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable)))
        {
            Skip = $"Set {Variable} to run against PostgreSQL.";
        }
    }
}

public sealed class PostgresTests
{
    [PostgresFact]
    public async Task Migrations_apply_and_letters_round_trip_on_postgres()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Database:Provider", "Postgres");
            builder.UseSetting("Database:ConnectionString", Environment.GetEnvironmentVariable(PostgresFactAttribute.Variable));
            builder.UseSetting("Workshop:SimulatedLetters", "false");
        });
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/health", UriKind.Relative))).StatusCode);

        var response = await client.PostAsJsonAsync("/api/letters", new SendLetterRequest("Noah", "toronto", "a hockey stick"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var receipt = await response.Content.ReadFromJsonAsync<LetterReceipt>();

        var status = await client.GetAsync(new Uri($"/api/letters/{receipt!.TrackingCode}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
    }
}
