using GlobalTrade.Domain;

namespace GlobalTrade.Application;

public interface IAccountExchangeStore
{
    Task<bool> TryApplyAsync(Guid accountId, ExchangeResponse exchange, CancellationToken cancellationToken);
}

public sealed class DemoExchange(IAccountExchangeStore store)
{
    public const decimal SimulatedUsdPerBrl = 0.20m;

    public static ExchangeResponse? Quote(decimal amountBrl)
    {
        if (amountBrl <= 0 || amountBrl > DemoAccount.MaxBalance ||
            amountBrl != decimal.Round(amountBrl, 2))
        {
            return null;
        }

        var exchange = BrlToUsdExchange.Calculate(amountBrl, SimulatedUsdPerBrl);
        return exchange.AmountUsd > 0 ? exchange : null;
    }

    public Task<bool> TryApplyAsync(ExchangeResponse exchange, CancellationToken cancellationToken) =>
        store.TryApplyAsync(DemoAccount.Id, exchange, cancellationToken);
}
