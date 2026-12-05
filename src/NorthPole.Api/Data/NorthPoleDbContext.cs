using Microsoft.EntityFrameworkCore;
using NorthPole.Core.Workshop;

namespace NorthPole.Api.Data;

/// <summary>A gift order as stored. Times are UTC <see cref="DateTime"/> so both PostgreSQL and SQLite can filter on them.</summary>
public sealed class OrderRecord
{
    public Guid Id { get; set; }

    /// <summary>Secret handed only to the sender, used to look up their own letter. Null for simulated letters.</summary>
    public string? TrackingCode { get; set; }

    public required string FirstName { get; set; }
    public required string CityId { get; set; }
    public required string Wish { get; set; }
    public required string CategoryKey { get; set; }
    public bool IsVisitor { get; set; }
    public Stage Stage { get; set; }
    public Stage? ParkedFrom { get; set; }
    public int Attempts { get; set; }
    public int TotalRetries { get; set; }
    public int ReworkCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>One line of the workshop's audit log.</summary>
public sealed class EventRecord
{
    public long Id { get; set; }
    public long Sequence { get; set; }
    public Guid? OrderId { get; set; }
    public WorkshopEventKind Kind { get; set; }
    public Stage? Stage { get; set; }
    public string? Elf { get; set; }
    public required string Message { get; set; }
    public DateTime At { get; set; }
}

public sealed class NorthPoleDbContext(DbContextOptions<NorthPoleDbContext> options) : DbContext(options)
{
    public DbSet<OrderRecord> Orders => Set<OrderRecord>();
    public DbSet<EventRecord> Events => Set<EventRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<OrderRecord>(order =>
        {
            order.ToTable("orders");
            order.HasKey(o => o.Id);
            order.Property(o => o.TrackingCode).HasMaxLength(32);
            order.HasIndex(o => o.TrackingCode).IsUnique();
            order.Property(o => o.FirstName).HasMaxLength(40);
            order.Property(o => o.CityId).HasMaxLength(40);
            order.Property(o => o.Wish).HasMaxLength(200);
            order.Property(o => o.CategoryKey).HasMaxLength(20);
            order.Property(o => o.Stage).HasConversion<string>().HasMaxLength(20);
            order.Property(o => o.ParkedFrom).HasConversion<string>().HasMaxLength(20);
            order.HasIndex(o => o.Stage);
            order.HasIndex(o => o.CompletedAt);
        });

        modelBuilder.Entity<EventRecord>(evt =>
        {
            evt.ToTable("events");
            evt.HasKey(e => e.Id);
            evt.Property(e => e.Kind).HasConversion<string>().HasMaxLength(30);
            evt.Property(e => e.Stage).HasConversion<string>().HasMaxLength(20);
            evt.Property(e => e.Elf).HasMaxLength(30);
            evt.Property(e => e.Message).HasMaxLength(300);
            evt.HasIndex(e => e.OrderId);
            evt.HasIndex(e => e.At);
        });
    }
}
