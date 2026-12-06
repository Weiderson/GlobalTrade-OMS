using GlobalTrade.Domain;
using Microsoft.EntityFrameworkCore;

namespace GlobalTrade.Infrastructure;

public sealed class GlobalTradeDbContext(DbContextOptions<GlobalTradeDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();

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

        account.HasData(new Account(DemoAccount.Id, "Investidor Demo", 10_000m, 500m, 0m));
    }
}
