using GlobalTrade.Application;
using GlobalTrade.Domain;

namespace GlobalTrade.Api;

internal static class BuyOrderEndpoints
{
    public static void MapBuyOrderEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/orders", CreateAsync)
            .Produces<OrderResponse>(202).ProducesValidationProblem().ProducesProblem(401).ProducesProblem(409);
        api.MapGet("/orders", ListAsync).Produces<OrderResponse[]>().ProducesProblem(401);
        api.MapGet("/orders/{orderId}", FindAsync)
            .Produces<OrderResponse>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(404);
    }

    private static async Task<IResult> CreateAsync(CreateOrderRequest request, IMarketDataProvider market,
        IBuyOrderStore orders, TimeProvider clock, CancellationToken cancellationToken)
    {
        if (!BuyOrders.IsSupportedSymbol(request.Symbol))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["symbol"] = ["Ativo inválido."] });
        }

        if (!BuyOrders.IsValidQuantity(request.Quantity))
        {
            return InvalidQuantity();
        }

        var quote = await market.GetQuoteAsync(request.Symbol, cancellationToken);
        var amount = BuyOrders.CalculateReservation(request.Quantity, quote.PriceUsd);
        if (amount == 0 || amount > DemoAccount.MaxBalance) return InvalidQuantity();

        var order = new Order(Guid.NewGuid(), DemoAccount.Id, request.Symbol, request.Quantity,
            quote.PriceUsd, amount, OrderStatus.Pending, clock.GetUtcNow());
        if (!await orders.TryCreateAsync(order, cancellationToken))
        {
            return Results.Problem(title: "O saldo USD disponível não permite criar a ordem.", statusCode: 409);
        }

        return Results.Accepted($"/api/orders/{order.Id}", BuyOrders.ToResponse(order));
    }

    private static async Task<IResult> ListAsync(IOrderRepository orders, CancellationToken cancellationToken) =>
        Results.Ok((await orders.ListAsync(DemoAccount.Id, cancellationToken)).Select(BuyOrders.ToResponse));

    private static async Task<IResult> FindAsync(Guid orderId, IOrderRepository orders, CancellationToken cancellationToken)
    {
        var order = await orders.FindAsync(DemoAccount.Id, orderId, cancellationToken);
        return order is null
            ? Results.Problem(title: "Ordem não encontrada.", statusCode: 404)
            : Results.Ok(BuyOrders.ToResponse(order));
    }

    private static IResult InvalidQuantity() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["quantity"] = ["Informe uma quantidade válida, com até seis casas decimais e valor total a partir de USD 0,01."]
        });
}
