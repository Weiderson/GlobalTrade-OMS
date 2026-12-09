using GlobalTrade.Domain;

namespace GlobalTrade.Infrastructure;

public sealed class SimulatedMarketDataProvider(TimeProvider clock) : IMarketDataProvider
{
    public Task<MarketQuote> GetQuoteAsync(string symbol, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var price = symbol switch
        {
            "AAPL" => 200m,
            "NVDA" => 140m,
            "MSFT" => 420m,
            "VOO" => 550m,
            "AMZN" => 195m,
            _ => throw new ArgumentOutOfRangeException(nameof(symbol), "Ativo inválido.")
        };

        return Task.FromResult(new MarketQuote(symbol, price, clock.GetUtcNow(), true));
    }
}
