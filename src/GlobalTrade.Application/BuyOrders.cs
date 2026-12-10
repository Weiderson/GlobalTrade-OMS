using GlobalTrade.Domain;
using System.Text.Json.Serialization;

namespace GlobalTrade.Application;

public sealed record OrderCreated(
    Guid MessageId, Guid OrderId, Guid AccountId, string Symbol, decimal Quantity,
    decimal UnitPriceUsd, decimal ReservedUsd, DateTimeOffset OccurredAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Origin = null);

public sealed record OrderStatusChanged(
    Guid MessageId, Guid OrderId, Guid AccountId, OrderStatus Status, DateTimeOffset OccurredAt, string? Reason,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Origin = null);

public interface IBuyOrderStore
{
    Task<bool> TryCreateAsync(Order order, string? origin, CancellationToken cancellationToken);
}

public static class BuyOrders
{
    public const string WebPanelOrigin = "WebPanel";
    public const decimal MaxPositionQuantity = 99_999_999_999_999.999999m;
    public static IReadOnlyList<string> Symbols { get; } = Array.AsReadOnly(["AAPL", "NVDA", "MSFT", "VOO", "AMZN"]);

    public static bool IsSupportedSymbol(string? symbol) => Symbols.Contains(symbol, StringComparer.Ordinal);

    public static bool IsValidQuantity(decimal quantity) =>
        quantity > 0 && quantity <= MaxPositionQuantity && decimal.Round(quantity, 6) == quantity;

    public static decimal CalculateReservation(decimal quantity, decimal unitPriceUsd) =>
        decimal.Round(quantity * unitPriceUsd, 2, MidpointRounding.AwayFromZero);

    public static OrderResponse ToResponse(Order order) =>
        new(order.Id, order.Symbol, order.Quantity, order.UnitPriceUsd, order.ReservedUsd, order.Status, order.CreatedAt);
}
