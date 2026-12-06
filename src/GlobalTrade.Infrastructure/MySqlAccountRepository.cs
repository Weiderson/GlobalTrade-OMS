using GlobalTrade.Application;
using GlobalTrade.Domain;
using Microsoft.EntityFrameworkCore;

namespace GlobalTrade.Infrastructure;

public sealed class MySqlAccountRepository(GlobalTradeDbContext db)
    : IAccountRepository, IAccountExchangeStore
{
    public Task<Account?> FindAsync(Guid accountId, CancellationToken cancellationToken) =>
        db.Accounts.AsNoTracking().SingleOrDefaultAsync(account => account.Id == accountId, cancellationToken);

    public async Task<bool> TryApplyAsync(Guid accountId, ExchangeResponse exchange, CancellationToken cancellationToken)
    {
        // The balance check and both writes share the same atomic InnoDB statement.
        var affectedRows = await db.Accounts
            .Where(account => account.Id == accountId
                && account.BrlBalance >= exchange.AmountBrl
                && account.UsdAvailable + account.UsdReserved <= DemoAccount.MaxBalance - exchange.AmountUsd)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(account => account.BrlBalance, account => account.BrlBalance - exchange.AmountBrl)
                .SetProperty(account => account.UsdAvailable, account => account.UsdAvailable + exchange.AmountUsd),
                cancellationToken);

        return affectedRows == 1;
    }
}
