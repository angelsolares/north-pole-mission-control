using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace NorthPole.Api.Data;

public enum DatabaseProvider
{
    /// <summary>Zero-setup file database for local runs and tests. Schema comes from the model.</summary>
    Sqlite,

    /// <summary>Production. Schema comes from EF Core migrations.</summary>
    Postgres,
}

public sealed class DatabaseOptions
{
    public const string Section = "Database";

    public DatabaseProvider Provider { get; set; } = DatabaseProvider.Sqlite;
    public string ConnectionString { get; set; } = "Data Source=northpole.db";
}

public static class DatabaseSetup
{
    public static IServiceCollection AddNorthPoleDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(DatabaseOptions.Section).Get<DatabaseOptions>() ?? new DatabaseOptions();
        services.AddSingleton(options);
        services.AddDbContext<NorthPoleDbContext>(db => Configure(db, options));
        return services;
    }

    public static void Configure(DbContextOptionsBuilder db, DatabaseOptions options)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(options);
        _ = options.Provider switch
        {
            DatabaseProvider.Postgres => db.UseNpgsql(options.ConnectionString),
            _ => db.UseSqlite(options.ConnectionString),
        };
    }

    /// <summary>Applies migrations on PostgreSQL; creates the schema directly on SQLite.</summary>
    public static async Task PrepareSchemaAsync(NorthPoleDbContext db, DatabaseOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(options);
        if (options.Provider == DatabaseProvider.Postgres)
        {
            await db.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }
    }
}

/// <summary>Lets <c>dotnet ef migrations add</c> build the PostgreSQL model without a running app or database.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<NorthPoleDbContext>
{
    public NorthPoleDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<NorthPoleDbContext>();
        builder.UseNpgsql("Host=localhost;Database=northpole_design");
        return new NorthPoleDbContext(builder.Options);
    }
}
