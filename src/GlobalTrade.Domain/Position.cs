namespace GlobalTrade.Domain;

public sealed record Position(Guid AccountId, string Symbol, decimal Quantity);
