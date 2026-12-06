using System.Text.Json;
using GlobalTrade.Application;
using GlobalTrade.Domain;
using GlobalTrade.Infrastructure;
using RabbitMQ.Client;

namespace GlobalTrade.Worker;

public sealed class MarketQuotesWorker(
    ConnectionFactory factory, IMarketDataProvider market, ILogger<MarketQuotesWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
                await RabbitTopology.DeclareAsync(channel, stoppingToken);
                using var timer = new PeriodicTimer(TimeSpan.FromSeconds(3));

                do
                {
                    var quotes = await Task.WhenAll(BuyOrders.Symbols.Select(
                        symbol => market.GetQuoteAsync(symbol, stoppingToken)));
                    foreach (var quote in quotes)
                    {
                        await channel.BasicPublishAsync(OrderMessaging.QuotesExchange, OrderMessaging.QuotesKey,
                            mandatory: false, body: JsonSerializer.SerializeToUtf8Bytes(quote, OrderMessaging.Json),
                            cancellationToken: stoppingToken);
                    }
                }
                while (await timer.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Publicação de cotações interrompida. Tentando reconectar.");
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
    }
}
