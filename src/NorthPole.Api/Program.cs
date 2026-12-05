using System.Globalization;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using NorthPole.Api.Data;
using NorthPole.Api.Endpoints;
using NorthPole.Api.Workshop;
using NorthPole.Core.Workshop;
using Polly;
using Polly.Retry;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;
var config = builder.Configuration;

// --- Workshop: one engine for the whole process, driven by hosted services ---
services.AddSingleton(TimeProvider.System);
services.Configure<WorkshopHostingOptions>(config.GetSection(WorkshopHostingOptions.Section));
services.AddSingleton(new WorkshopOptions());
services.AddSingleton(sp => new WorkshopEngine(sp.GetRequiredService<WorkshopOptions>(), sp.GetRequiredService<TimeProvider>(), new Random()));
services.AddSingleton<ViewerTracker>();
services.AddSingleton<ActivityFeed>();
services.AddSingleton<PersistenceBuffer>();

// Registration order matters: the bootstrapper finishes before the writer and the loop start.
services.AddHostedService<WorkshopBootstrapper>();
services.AddHostedService<PersistenceWriter>();
services.AddHostedService<WorkshopLoop>();

// --- Data ---
services.AddNorthPoleDatabase(config);
services.AddResiliencePipeline(PersistenceWriter.PipelineName, pipeline => pipeline.AddRetry(new RetryStrategyOptions
{
    MaxRetryAttempts = 3,
    Delay = TimeSpan.FromMilliseconds(300),
    BackoffType = DelayBackoffType.Exponential,
    UseJitter = true,
    ShouldHandle = new PredicateBuilder().Handle<Exception>(ex => ex is not OperationCanceledException),
}));
services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

// --- HTTP and real time ---
services.ConfigureHttpJsonOptions(json => json.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
services.AddSignalR().AddJsonProtocol(json => json.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
services.AddProblemDetails();
services.AddOpenApi();

var limits = config.GetSection(RateLimitOptions.Section).Get<RateLimitOptions>() ?? new RateLimitOptions();
services.AddRateLimiter(rateLimiter =>
{
    rateLimiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    rateLimiter.OnRejected = async (context, cancellationToken) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        await TypedResults.Problem(
            statusCode: StatusCodes.Status429TooManyRequests,
            title: "The elves need a breather",
            detail: "Too many requests from your connection. Please try again in a minute.").ExecuteAsync(context.HttpContext);
    };

    AddPerClientLimit(rateLimiter, RateLimitPolicies.Letters, limits.LettersPerMinute);
    AddPerClientLimit(rateLimiter, RateLimitPolicies.Storm, limits.StormsPerMinute);
    AddPerClientLimit(rateLimiter, RateLimitPolicies.Rescue, limits.RescuesPerMinute);
});

// Behind a hosting platform's proxy the client IP arrives in X-Forwarded-For.
var trustForwardedHeaders = config.GetValue<bool>("TrustForwardedHeaders");
services.Configure<ForwardedHeadersOptions>(forwarded =>
{
    forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    forwarded.KnownIPNetworks.Clear();
    forwarded.KnownProxies.Clear();
});

var app = builder.Build();

if (trustForwardedHeaders)
{
    app.UseForwardedHeaders();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers.XContentTypeOptions = "nosniff";
    headers.XFrameOptions = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next(context);
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRateLimiter();

app.MapOpenApi();
app.MapScalarApiReference("/docs", scalar => scalar.WithTitle("North Pole Mission Control API"));
app.MapHealthChecks("/health");
app.MapNorthPoleApi();
app.MapHub<WorkshopHub>(WorkshopHub.Route);
app.MapFallbackToFile("index.html");

await app.RunAsync();

static void AddPerClientLimit(RateLimiterOptions options, string policy, int permitsPerMinute) =>
    options.AddPolicy(policy, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitsPerMinute,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        }));

/// <summary>Healthy when the database answers.</summary>
internal sealed class DatabaseHealthCheck(NorthPoleDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        await db.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Database unreachable");
}

/// <summary>Exposed for WebApplicationFactory in the integration tests.</summary>
public partial class Program;
