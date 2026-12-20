using Microsoft.EntityFrameworkCore;
using VyshMarket.Payments.Domain;

namespace VyshMarket.Payments.Infrastructure.Persistence;

public sealed class PaymentsDbContext(DbContextOptions<PaymentsDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Account>(entity =>
        {
            entity.ToTable("accounts", table => table.HasCheckConstraint(
                "ck_accounts_balance_nonnegative",
                "\"Balance\" >= 0"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.UserId).HasMaxLength(Account.MaximumUserIdLength).IsRequired();
            entity.Property(x => x.Balance).HasPrecision(18, 2);
            entity.HasIndex(x => x.UserId).IsUnique();
        });

        modelBuilder.Entity<PaymentTransaction>(entity =>
        {
            entity.ToTable("payment_transactions", table =>
            {
                table.HasCheckConstraint(
                    "ck_payment_transactions_amount_range",
                    "\"Amount\" >= 0.01 AND \"Amount\" <= 1000000000");
                table.HasCheckConstraint(
                    "ck_payment_transactions_status_failure_reason",
                    "(\"Status\" = 'Succeeded' AND \"FailureReason\" IS NULL) OR " +
                    "(\"Status\" = 'Failed' AND \"FailureReason\" IS NOT NULL)");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.UserId).HasMaxLength(Account.MaximumUserIdLength).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            entity.Property(x => x.FailureReason).HasMaxLength(250);
            entity.HasIndex(x => x.OrderId).IsUnique();
            entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
        });

        modelBuilder.Entity<InboxMessage>(entity =>
        {
            entity.ToTable("payments_inbox");
            entity.HasKey(x => x.MessageId);
            entity.Property(x => x.EventType).HasMaxLength(120).IsRequired();
        });

        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.ToTable("payments_outbox");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.EventType).HasMaxLength(120).IsRequired();
            entity.Property(x => x.RoutingKey).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Payload).IsRequired();
            entity.Property(x => x.LastError).HasMaxLength(1000);
            entity.HasIndex(x => new { x.PublishedAtUtc, x.NextAttemptAtUtc, x.CreatedAtUtc });
        });
    }
}
