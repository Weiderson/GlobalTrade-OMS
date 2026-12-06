using System.Text.Json;
using GlobalTrade.Application;
using GlobalTrade.Domain;
using GlobalTrade.Infrastructure;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;

namespace GlobalTrade.Api;

internal sealed class MarketEventRelay(
    ConnectionFactory factory, IHubContext<MarketHub> hub, ILogger<MarketEventRelay> logger)
    : RabbitEventConsumer(factory, logger, OrderMessaging.StatusQueue, OrderMessaging.QuotesQueue)
{
    protected override async ValueTask HandleAsync(BasicGetResult delivery, CancellationToken cancellationToken)
    {
        var listeners = hub.Clients.Group(MarketHub.DemoGroup);
        switch (delivery.RoutingKey)
        {
            case OrderMessaging.QuotesKey:
                var quote = Read<MarketQuote>(delivery);
                if (!BuyOrders.IsSupportedSymbol(quote.Symbol) || quote.PriceUsd <= 0 || quote.QuotedAt == default)
                {
                    throw new JsonException("Cotação inválida.");
                }

                await listeners.SendAsync("MarketQuoteUpdated", quote, cancellationToken);
                break;
            case OrderMessaging.StatusKey:
                var update = Read<OrderStatusChanged>(delivery);
                ValidateMessageId(delivery, update.MessageId);
                if (update.AccountId != DemoAccount.Id) return;

                if (update.OrderId == Guid.Empty || update.OccurredAt == default ||
                    update.Status is not (OrderStatus.Executed or OrderStatus.Rejected))
                {
                    throw new JsonException("Atualização de ordem inválida.");
                }

                await listeners.SendAsync("OrderStatusChanged", new
                {
                    update.MessageId,
                    update.OrderId,
                    Status = update.Status.ToString(),
                    update.OccurredAt,
                    update.Reason
                }, cancellationToken);
                break;
            default:
                throw new JsonException("Rota de mercado desconhecida.");
        }
    }
}
