using Microsoft.EntityFrameworkCore;
using VyshMarket.Orders.Domain;

namespace VyshMarket.Orders.Infrastructure.Persistence;

public sealed class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Order>(entity =>
        {
            entity.ToTable("orders", table =>
            {
                table.HasCheckConstraint(
                    "ck_orders_amount_range",
                    "\"Amount\" >= 0.01 AND \"Amount\" <= 1000000000");
                table.HasCheckConstraint(
                    "ck_orders_status_valid",
                    "\"Status\" IN ('New', 'Finished', 'Cancelled')");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.UserId).HasMaxLength(Order.MaximumUserIdLength).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Description).HasMaxLength(Order.MaximumDescriptionLength).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            entity.Property(x => x.UpdatedAtUtc).IsConcurrencyToken();
            entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
        });

        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.ToTable("orders_outbox");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.EventType).HasMaxLength(120).IsRequired();
            entity.Property(x => x.RoutingKey).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Payload).IsRequired();
            entity.Property(x => x.LastError).HasMaxLength(1000);
            entity.HasIndex(x => new { x.PublishedAtUtc, x.NextAttemptAtUtc, x.CreatedAtUtc });
        });

        modelBuilder.Entity<InboxMessage>(entity =>
        {
            entity.ToTable("orders_inbox");
            entity.HasKey(x => x.MessageId);
            entity.Property(x => x.EventType).HasMaxLength(120).IsRequired();
        });
    }
}
