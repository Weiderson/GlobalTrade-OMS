namespace GlobalTrade.Domain;

public sealed record OrderAuditLog(
    Guid OrderId, Guid MessageId, OrderStatus Status, DateTimeOffset OccurredAt, string? Reason, string? Origin = null);
