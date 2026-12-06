namespace GlobalTrade.Application;

public static class BrlToUsdExchange
{
    public const decimal SpreadRate = 0.005m;

    public static ExchangeResponse Calculate(decimal amountBrl, decimal usdPerBrl)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amountBrl);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(usdPerBrl);

        var amountUsd = decimal.Round(
            amountBrl * usdPerBrl * (1m - SpreadRate), 2, MidpointRounding.AwayFromZero);

        return new ExchangeResponse(amountBrl, usdPerBrl, SpreadRate, amountUsd);
    }
}
