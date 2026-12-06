using System.Net;
using GlobalTrade.Domain;
using GlobalTrade.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GlobalTrade.UnitTests;

public sealed class MarketDataProviderTests
{
    [Fact]
    public async Task SimulationIsDefaultAndMakesNoHttpRequest()
    {
        using var services = BuildProvider(false, (_, _) => throw new InvalidOperationException("HTTP inesperado."));
        var quotes = services.GetRequiredService<IMarketDataProvider>();

        var quote = await quotes.GetQuoteAsync("AAPL", CancellationToken.None);

        Assert.True(quote.IsSimulated);
        Assert.Equal(200m, quote.PriceUsd);
    }

    [Fact]
    public async Task ExternalQuoteUsesHeaderAndConcurrentCallsReuseIt()
    {
        var calls = 0;
        using var services = BuildProvider(true, (request, _) =>
        {
            Interlocked.Increment(ref calls);
            Assert.Equal("https://finnhub.io/api/v1/quote?symbol=AAPL", request.RequestUri?.AbsoluteUri);
            Assert.Equal("test-only", Assert.Single(request.Headers.GetValues("X-Finnhub-Token")));
            return Task.FromResult(Reply(HttpStatusCode.OK, """{"c":184.125,"t":1765022400}"""));
        });
        var quotes = services.GetRequiredService<IMarketDataProvider>();
        var first = quotes.GetQuoteAsync("AAPL", CancellationToken.None);
        var second = quotes.GetQuoteAsync("AAPL", CancellationToken.None);

        var results = await Task.WhenAll(first, second);

        var expected = new MarketQuote("AAPL", 184.13m, DateTimeOffset.FromUnixTimeSeconds(1765022400), false);
        Assert.All(results, quote => Assert.Equal(expected, quote));
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, "{}")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "{}")]
    [InlineData(HttpStatusCode.OK, "invalid")]
    [InlineData(HttpStatusCode.OK, """{"c":0,"t":0}""")]
    public async Task HttpAndPayloadFailuresFallBack(HttpStatusCode status, string response)
    {
        using var services = BuildProvider(true, (_, _) => Task.FromResult(Reply(status, response)));
        var quote = await services.GetRequiredService<IMarketDataProvider>().GetQuoteAsync("AAPL", CancellationToken.None);

        Assert.True(quote.IsSimulated);
        Assert.Equal(200m, quote.PriceUsd);
    }

    [Fact]
    public async Task ExternalTimeoutFallsBackToSimulation()
    {
        using var services = BuildProvider(true, async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            throw new InvalidOperationException("A consulta deveria ter sido cancelada.");
        });

        var quote = await services.GetRequiredService<IMarketDataProvider>()
            .GetQuoteAsync("AAPL", CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(8));

        Assert.True(quote.IsSimulated);
    }

    [Fact]
    public async Task CallerCancellationPropagates()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var services = BuildProvider(true, async (_, token) =>
        {
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            throw new InvalidOperationException("A consulta deveria ter sido cancelada.");
        });
        using var cancellation = new CancellationTokenSource();
        var pending = services.GetRequiredService<IMarketDataProvider>().GetQuoteAsync("AAPL", cancellation.Token);

        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    [Fact]
    public async Task ExternalModeWithoutTokenFallsBackWithoutMakingARequest()
    {
        using var services = BuildProvider(true, (_, _) => throw new InvalidOperationException("HTTP inesperado."), "");
        var quote = await services.GetRequiredService<IMarketDataProvider>().GetQuoteAsync("AAPL", CancellationToken.None);

        Assert.True(quote.IsSimulated);
    }

    [Fact]
    public async Task ExternalModeRecoversAfterCachedFallbackExpires()
    {
        var clock = new TestClock();
        var calls = 0;
        using var services = BuildProvider(true, (_, _) => Task.FromResult(++calls == 1
            ? Reply(HttpStatusCode.ServiceUnavailable, "{}")
            : Reply(HttpStatusCode.OK, """{"c":184,"t":1765022400}""")), clock: clock);
        var quotes = services.GetRequiredService<IMarketDataProvider>();

        Assert.True((await quotes.GetQuoteAsync("AAPL", CancellationToken.None)).IsSimulated);
        Assert.True((await quotes.GetQuoteAsync("AAPL", CancellationToken.None)).IsSimulated);
        Assert.Equal(1, calls);

        clock.Advance(TimeSpan.FromSeconds(15));

        var recovered = await quotes.GetQuoteAsync("AAPL", CancellationToken.None);
        Assert.False(recovered.IsSimulated);
        Assert.Equal(184m, recovered.PriceUsd);
        Assert.Equal(2, calls);
    }

    private static ServiceProvider BuildProvider(bool enabled,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond, string key = "test-only", TimeProvider? clock = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["MarketData:UseExternalApi"] = enabled.ToString(),
            ["MarketData:ApiKey"] = key,
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddGlobalTradeMarketData(configuration);
        if (clock is not null) services.AddSingleton(clock);
        services.AddHttpClient(ExternalMarketDataProvider.ClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(respond));
        return services.BuildServiceProvider();
    }

    private static HttpResponseMessage Reply(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset now = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => now;
        public void Advance(TimeSpan interval) => now += interval;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            respond(request, cancellationToken);
    }
}
