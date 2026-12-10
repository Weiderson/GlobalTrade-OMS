using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using GlobalTrade.Domain;

namespace GlobalTrade.Application;

public sealed record AccountResponse(
    Guid Id, string Name, decimal BrlBalance, decimal UsdAvailable, decimal UsdReserved);

public sealed record ExchangeRequest(decimal AmountBrl);

public sealed record ExchangeResponse(
    decimal AmountBrl, decimal UsdPerBrl, decimal SpreadRate, decimal AmountUsd);

public sealed record CreateOrderRequest([Required(ErrorMessage = "Informe o ativo.")] string Symbol, decimal Quantity);

public sealed record OrderResponse(
    Guid Id,
    string Symbol,
    decimal Quantity,
    decimal UnitPriceUsd,
    decimal ReservedUsd,
    [property: JsonConverter(typeof(JsonStringEnumConverter<OrderStatus>))] OrderStatus Status,
    DateTimeOffset CreatedAt);

public sealed record OrderAuditEntryResponse(
    Guid MessageId,
    [property: JsonConverter(typeof(JsonStringEnumConverter<OrderStatus>))] OrderStatus Status,
    DateTimeOffset OccurredAt,
    string? Reason,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Origin = null);
