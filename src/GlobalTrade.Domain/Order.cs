namespace GlobalTrade.Domain;

public sealed record Order(
    Guid Id,
    Guid AccountId,
    string Symbol,
    decimal Quantity,
    decimal UnitPriceUsd,
    decimal ReservedUsd,
    OrderStatus Status,
    DateTimeOffset CreatedAt);
