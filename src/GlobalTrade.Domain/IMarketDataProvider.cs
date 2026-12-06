namespace GlobalTrade.Domain;

public interface IMarketDataProvider
{
    Task<MarketQuote> GetQuoteAsync(string symbol, CancellationToken cancellationToken);
}

public sealed record MarketQuote(
    string Symbol, decimal PriceUsd, DateTimeOffset QuotedAt, bool IsSimulated);
