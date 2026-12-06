namespace GlobalTrade.Domain;

public sealed record Account(
    Guid Id, string Name, decimal BrlBalance, decimal UsdAvailable, decimal UsdReserved);
