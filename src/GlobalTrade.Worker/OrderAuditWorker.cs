using System.Text.Json;
using GlobalTrade.Application;
using GlobalTrade.Domain;
using GlobalTrade.Infrastructure;
using RabbitMQ.Client;

namespace GlobalTrade.Worker;

public sealed class OrderAuditWorker(
    ConnectionFactory factory, MongoOrderAuditRepository audit, ILogger<OrderAuditWorker> logger)
    : RabbitEventConsumer(factory, logger, OrderMessaging.AuditQueue)
{
    protected override async ValueTask HandleAsync(BasicGetResult delivery, CancellationToken cancellationToken)
    {
        var routingKey = delivery.RoutingKey == OrderMessaging.AuditQueue
            ? delivery.BasicProperties.Type
            : delivery.RoutingKey;
        var entry = routingKey switch
        {
            OrderMessaging.CreatedKey => FromOrderCreated(Read<OrderCreated>(delivery)),
            OrderMessaging.StatusKey => FromStatusChanged(Read<OrderStatusChanged>(delivery)),
            _ => throw new JsonException("Rota de auditoria desconhecida.")
        };

        ValidateMessageId(delivery, entry.MessageId);
        if (entry.OrderId == Guid.Empty || entry.OccurredAt == default)
        {
            throw new JsonException("Ordem ou data de auditoria inválida.");
        }

        using var scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["OrderId"] = entry.OrderId,
            ["MessageId"] = entry.MessageId
        });
        await audit.RecordAsync(entry, cancellationToken);
        logger.LogInformation("Evento de auditoria {Status} persistido.", entry.Status);
    }

    private static OrderAuditLog FromOrderCreated(OrderCreated message) =>
        new(message.OrderId, message.MessageId, OrderStatus.Pending, message.OccurredAt, null, message.Origin);

    private static OrderAuditLog FromStatusChanged(OrderStatusChanged message)
    {
        if (message.Status is not (OrderStatus.Executed or OrderStatus.Rejected))
        {
            throw new JsonException("Status final inválido.");
        }

        return new OrderAuditLog(message.OrderId, message.MessageId, message.Status, message.OccurredAt, message.Reason,
            message.Origin);
    }
}
