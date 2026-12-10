using GlobalTrade.Application;
using GlobalTrade.Domain;
using MongoDB.Driver;
using System.Globalization;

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
        api.MapGet("/orders/{orderId}/audit", AuditAsync)
            .Produces<OrderAuditEntryResponse[]>().ProducesProblem(400).ProducesProblem(401)
            .ProducesProblem(404).ProducesProblem(503);
    }

    private static Task<IResult> CreateAsync(CreateOrderRequest request, HttpRequest httpRequest,
        IMarketDataProvider market, IBuyOrderStore orders, TimeProvider clock, IdempotentRequests requests,
        CancellationToken cancellationToken)
    {
        if (!BuyOrders.IsSupportedSymbol(request.Symbol))
        {
            return Task.FromResult(Results.ValidationProblem(
                new Dictionary<string, string[]> { ["symbol"] = ["Ativo inválido."] }, title: "Ativo inválido."));
        }

        if (!BuyOrders.IsValidQuantity(request.Quantity))
        {
            return Task.FromResult(InvalidQuantity());
        }

        string? origin = null;
        if (httpRequest.Headers.TryGetValue("X-Order-Origin", out var values))
        {
            if (values.Count != 1 || values[0] != BuyOrders.WebPanelOrigin)
            {
                return Task.FromResult(Results.ValidationProblem(
                    new Dictionary<string, string[]> { ["origin"] = ["Origem da ordem inválida."] },
                    title: "Origem da ordem inválida."));
            }

            origin = values[0];
        }

        var fingerprint = request.Symbol + ":" + request.Quantity.ToString("G29", CultureInfo.InvariantCulture);
        return requests.ExecuteAsync<OrderResponse>(httpRequest, "buy", fingerprint,
            () => CreateOrderAsync(request, origin, market, orders, clock, cancellationToken), AcceptOrder, cancellationToken);
    }

    private static async Task<IResult> CreateOrderAsync(CreateOrderRequest request, string? origin, IMarketDataProvider market,
        IBuyOrderStore orders, TimeProvider clock, CancellationToken cancellationToken)
    {
        var quote = await market.GetQuoteAsync(request.Symbol, cancellationToken);
        if (quote.PriceUsd > DemoAccount.MaxBalance / request.Quantity) return InvalidQuantity();

        var amount = BuyOrders.CalculateReservation(request.Quantity, quote.PriceUsd);
        if (amount == 0 || amount > DemoAccount.MaxBalance) return InvalidQuantity();

        var order = new Order(Guid.NewGuid(), DemoAccount.Id, request.Symbol, request.Quantity,
            quote.PriceUsd, amount, OrderStatus.Pending, clock.GetUtcNow());
        if (!await orders.TryCreateAsync(order, origin, cancellationToken))
        {
            return Results.Problem(title: "O saldo USD disponível não permite criar a ordem.", statusCode: 409);
        }

        return AcceptOrder(BuyOrders.ToResponse(order));
    }

    private static IResult AcceptOrder(OrderResponse order) => Results.Accepted($"/api/orders/{order.Id}", order);

    private static async Task<IResult> ListAsync(IOrderRepository orders, CancellationToken cancellationToken) =>
        Results.Ok((await orders.ListAsync(DemoAccount.Id, cancellationToken)).Select(BuyOrders.ToResponse));

    private static async Task<IResult> FindAsync(Guid orderId, IOrderRepository orders, CancellationToken cancellationToken)
    {
        var order = await orders.FindAsync(DemoAccount.Id, orderId, cancellationToken);
        return order is null
            ? Results.Problem(title: "Ordem não encontrada.", statusCode: 404)
            : Results.Ok(BuyOrders.ToResponse(order));
    }

    private static async Task<IResult> AuditAsync(Guid orderId, IOrderRepository orders, IServiceProvider services,
        CancellationToken cancellationToken)
    {
        if (await orders.FindAsync(DemoAccount.Id, orderId, cancellationToken) is null)
        {
            return Results.Problem(title: "Ordem não encontrada.", statusCode: 404);
        }

        var audit = services.GetService<IOrderAuditRepository>();
        if (audit is null) return AuditUnavailable();

        try
        {
            var entries = await audit.ListAsync(orderId, cancellationToken);
            return Results.Ok(entries.Select(entry => new OrderAuditEntryResponse(
                entry.MessageId, entry.Status, entry.OccurredAt, entry.Reason, entry.Origin)));
        }
        catch (Exception ex) when (ex is MongoException or TimeoutException)
        {
            services.GetRequiredService<ILoggerFactory>().CreateLogger("OrderAudit")
                .LogWarning(ex, "Auditoria indisponível para a ordem {OrderId}.", orderId);
            return AuditUnavailable();
        }
    }

    private static IResult AuditUnavailable() =>
        Results.Problem(title: "Auditoria temporariamente indisponível.", statusCode: 503);

    private static IResult InvalidQuantity() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["quantity"] = ["Informe uma quantidade válida, com até seis casas decimais e valor total a partir de USD 0,01."]
        }, title: "Quantidade inválida.");
}
