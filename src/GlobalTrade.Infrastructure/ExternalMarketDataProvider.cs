using System.Net.Http.Json;
using System.Text.Json.Serialization;
using GlobalTrade.Domain;
using Microsoft.Extensions.Options;

namespace GlobalTrade.Infrastructure;

public sealed class ExternalMarketDataProvider(IHttpClientFactory clients, IOptions<MarketDataOptions> options)
    : IMarketDataProvider
{
    public const string ClientName = "Finnhub";
    private const long MaxUnixSeconds = 253402300799;

    public async Task<MarketQuote> GetQuoteAsync(string symbol, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.ApiKey))
        {
            throw new HttpRequestException("Token de cotação externa ausente.");
        }

        using var client = clients.CreateClient(ClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, "quote?symbol=" + Uri.EscapeDataString(symbol));
        request.Headers.Add("X-Finnhub-Token", options.Value.ApiKey.Trim());
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        var quote = await response.Content.ReadFromJsonAsync<FinnhubQuote>(cancellationToken);
        if (quote is null || quote.Price <= 0 || quote.Price > DemoAccount.MaxBalance ||
            quote.Timestamp is <= 0 or > MaxUnixSeconds)
        {
            throw new InvalidDataException("O provedor externo retornou uma cotação inválida.");
        }

        var price = decimal.Round(quote.Price, 2, MidpointRounding.AwayFromZero);
        if (price == 0)
        {
            throw new InvalidDataException("A cotação externa não alcança um centavo de dólar.");
        }

        return new MarketQuote(symbol, price, DateTimeOffset.FromUnixTimeSeconds(quote.Timestamp), false);
    }

    private sealed record FinnhubQuote(
        [property: JsonPropertyName("c")] decimal Price,
        [property: JsonPropertyName("t")] long Timestamp);
}
