using GlobalTrade.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GlobalTrade.Infrastructure;

public sealed class MarketDataOptions
{
    public bool UseExternalApi { get; set; }
    public string ApiKey { get; set; } = string.Empty;
}

public static class MarketDataRegistration
{
    public static IServiceCollection AddGlobalTradeMarketData(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<MarketDataOptions>(configuration.GetSection("MarketData"));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<SimulatedMarketDataProvider>();
        services.AddSingleton<ExternalMarketDataProvider>();

        services.AddHttpClient(ExternalMarketDataProvider.ClientName, client =>
        {
            client.BaseAddress = new Uri("https://finnhub.io/api/v1/");
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

        services.AddSingleton<IMarketDataProvider>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<MarketDataOptions>>();
            return options.Value.UseExternalApi
                ? ActivatorUtilities.CreateInstance<ResilientMarketDataProvider>(provider)
                : provider.GetRequiredService<SimulatedMarketDataProvider>();
        });

        return services;
    }
}
