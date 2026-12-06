using System.Collections.Concurrent;
using System.Text.Json;
using GlobalTrade.Domain;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Timeout;

namespace GlobalTrade.Infrastructure;

public sealed class ResilientMarketDataProvider(
    ExternalMarketDataProvider external,
    SimulatedMarketDataProvider simulated,
    TimeProvider clock,
    ILogger<ResilientMarketDataProvider> logger) : IMarketDataProvider, IDisposable
{
    private static readonly ResiliencePipeline Deadline = new ResiliencePipelineBuilder()
        .AddTimeout(TimeSpan.FromSeconds(2))
        .Build();

    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(15);
    private readonly ConcurrentDictionary<string, QuoteSlot> slots = new(StringComparer.Ordinal);

    public async Task<MarketQuote> GetQuoteAsync(string symbol, CancellationToken cancellationToken)
    {
        var slot = slots.GetOrAdd(symbol, static _ => new QuoteSlot());
        await slot.Gate.WaitAsync(cancellationToken);
        try
        {
            if (slot.Quote is { } recent && clock.GetUtcNow() < slot.ExpiresAt)
            {
                return recent;
            }

            MarketQuote quote;
            try
            {
                quote = await Deadline.ExecuteAsync(
                    token => new ValueTask<MarketQuote>(external.GetQuoteAsync(symbol, token)), cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested &&
                ex is TimeoutRejectedException or HttpRequestException or IOException or InvalidDataException or JsonException or FormatException)
            {
                logger.LogWarning("Cotação externa indisponível para {Symbol} ({FailureType}). Usando simulação.",
                    symbol, ex.GetType().Name);
                quote = await simulated.GetQuoteAsync(symbol, cancellationToken);
            }

            slot.Quote = quote;
            slot.ExpiresAt = clock.GetUtcNow() + RefreshInterval;
            return quote;
        }
        finally
        {
            slot.Gate.Release();
        }
    }

    public void Dispose()
    {
        foreach (var slot in slots.Values) slot.Gate.Dispose();
    }

    private sealed class QuoteSlot
    {
        public SemaphoreSlim Gate { get; } = new(1, 1);
        public MarketQuote? Quote { get; set; }
        public DateTimeOffset ExpiresAt { get; set; }
    }
}
