using GlobalTrade.Application;
using GlobalTrade.Domain;
using Microsoft.EntityFrameworkCore;

namespace GlobalTrade.Infrastructure;

public sealed class MySqlAccountRepository(GlobalTradeDbContext db)
    : IAccountRepository, IAccountExchangeStore
{
    public Task<Account?> FindAsync(Guid accountId, CancellationToken cancellationToken) =>
        db.Accounts.AsNoTracking().SingleOrDefaultAsync(account => account.Id == accountId, cancellationToken);

    public Task<int> ReplenishLowDemoBalanceAsync(CancellationToken cancellationToken) =>
        db.Accounts.Where(account => account.Id == DemoAccount.Id && account.BrlBalance < DemoAccount.BrlRefillThreshold)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.BrlBalance, DemoAccount.InitialBrlBalance),
                cancellationToken);

    public async Task<bool> TryApplyAsync(Guid accountId, ExchangeResponse exchange, CancellationToken cancellationToken)
    {
        // O InnoDB verifica, debita e repõe o saldo da conta demo na mesma atualização do crédito em USD.
        var affectedRows = await db.Accounts
            .Where(account => account.Id == accountId
                && account.BrlBalance >= exchange.AmountBrl
                && account.UsdAvailable + account.UsdReserved <= DemoAccount.MaxBalance - exchange.AmountUsd)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(account => account.BrlBalance, account =>
                    account.Id == DemoAccount.Id && account.BrlBalance - exchange.AmountBrl < DemoAccount.BrlRefillThreshold
                        ? DemoAccount.InitialBrlBalance
                        : account.BrlBalance - exchange.AmountBrl)
                .SetProperty(account => account.UsdAvailable, account => account.UsdAvailable + exchange.AmountUsd),
                cancellationToken);

        return affectedRows == 1;
    }
}
