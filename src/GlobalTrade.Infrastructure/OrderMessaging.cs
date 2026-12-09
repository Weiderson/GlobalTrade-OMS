using System.Text.Json;
using System.Text.Json.Serialization;

namespace GlobalTrade.Infrastructure;

public static class OrderMessaging
{
    public const string Exchange = "globaltrade.orders";
    public const string DeadLetterExchange = "globaltrade.orders.dlx";
    public const string CreatedKey = "order.created";
    public const string StatusKey = "order.status.changed";
    public const string ExecutionQueue = "globaltrade.orders.execute";
    public const string ExecutionDeadLetterQueue = ExecutionQueue + ".dlq";
    public const string ExecutionQuarantineQueue = ExecutionQueue + ".quarantine";
    public const string StatusQueue = "globaltrade.orders.status";
    public const string ExecutionFailedKey = "order.execution.failed";
    public const string StatusFailedKey = "order.status.failed";

    public const string AuditQueue = "globaltrade.orders.audit";
    public const string AuditFailedKey = "order.audit.failed";
    public const string QuotesExchange = "globaltrade.market";
    public const string QuotesKey = "market.quote.updated";
    public const string QuotesQueue = "globaltrade.market.quotes";

    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
}

public sealed record OutboxMessage(
    Guid Id, Guid OrderId, string RoutingKey, string Payload, DateTime CreatedAt, DateTime? PublishedAt, DateTime? AuditPublishedAt = null);

public sealed record ProcessedMessage(Guid Id, Guid OrderId, DateTime ProcessedAt);
