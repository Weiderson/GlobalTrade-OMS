using GlobalTrade.Domain;
using Microsoft.EntityFrameworkCore;

namespace GlobalTrade.Infrastructure;

public sealed class GlobalTradeDbContext(DbContextOptions<GlobalTradeDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Position> Positions => Set<Position>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();
    public DbSet<RequestReceipt> RequestReceipts => Set<RequestReceipt>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        var account = builder.Entity<Account>();
        account.ToTable("Accounts");
        account.HasKey(entry => entry.Id);
        account.Property(entry => entry.Id).HasConversion<string>().HasMaxLength(36);
        account.Property(entry => entry.Name).HasMaxLength(100);
        account.Property(entry => entry.BrlBalance).HasPrecision(18, 2);
        account.Property(entry => entry.UsdAvailable).HasPrecision(18, 2);
        account.Property(entry => entry.UsdReserved).HasPrecision(18, 2);

        account.HasData(new Account(DemoAccount.Id, "Investidor Demo", DemoAccount.InitialBrlBalance, 500m, 0m));

        var order = builder.Entity<Order>();
        order.HasKey(entry => entry.Id);
        order.Property(entry => entry.Id).HasConversion<string>().HasMaxLength(36);
        order.Property(entry => entry.AccountId).HasConversion<string>().HasMaxLength(36);
        order.Property(entry => entry.Symbol).HasMaxLength(5);
        order.Property(entry => entry.Quantity).HasPrecision(20, 6);
        order.Property(entry => entry.UnitPriceUsd).HasPrecision(18, 2);
        order.Property(entry => entry.ReservedUsd).HasPrecision(18, 2);
        order.Property(entry => entry.Status).HasConversion<string>().HasMaxLength(8);
        order.Property(entry => entry.CreatedAt).HasConversion(
            value => value.UtcDateTime,
            value => new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc)));
        order.HasIndex(entry => new { entry.AccountId, entry.CreatedAt });
        order.HasOne<Account>().WithMany().HasForeignKey(entry => entry.AccountId);

        var position = builder.Entity<Position>();
        position.HasKey(entry => new { entry.AccountId, entry.Symbol });
        position.Property(entry => entry.AccountId).HasConversion<string>().HasMaxLength(36);
        position.Property(entry => entry.Symbol).HasMaxLength(5);
        position.Property(entry => entry.Quantity).HasPrecision(20, 6);
        position.HasOne<Account>().WithMany().HasForeignKey(entry => entry.AccountId);

        var outbox = builder.Entity<OutboxMessage>();
        outbox.HasKey(entry => entry.Id);
        outbox.Property(entry => entry.Id).HasConversion<string>().HasMaxLength(36);
        outbox.Property(entry => entry.OrderId).HasConversion<string>().HasMaxLength(36);
        outbox.Property(entry => entry.RoutingKey).HasMaxLength(32);
        outbox.HasIndex(entry => new { entry.PublishedAt, entry.CreatedAt });
        outbox.HasIndex(entry => new { entry.AuditPublishedAt, entry.CreatedAt });

        var processed = builder.Entity<ProcessedMessage>();
        processed.HasKey(entry => entry.Id);
        processed.Property(entry => entry.Id).HasConversion<string>().HasMaxLength(36);
        processed.Property(entry => entry.OrderId).HasConversion<string>().HasMaxLength(36);

        var receipt = builder.Entity<RequestReceipt>();
        receipt.HasKey(entry => new { entry.AccountId, entry.Operation, entry.RequestKey });
        receipt.Property(entry => entry.AccountId).HasConversion<string>().HasMaxLength(36);
        receipt.Property(entry => entry.Operation).HasMaxLength(16);
        receipt.Property(entry => entry.RequestKey).HasConversion<string>().HasMaxLength(36);
        receipt.Property(entry => entry.Fingerprint).HasMaxLength(64);
    }
}
