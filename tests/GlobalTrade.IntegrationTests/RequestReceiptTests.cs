using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GlobalTrade.Application;
using GlobalTrade.Domain;
using GlobalTrade.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GlobalTrade.IntegrationTests;

public sealed partial class DemoAccountTests
{
    [Fact]
    public async Task ConcurrentRequestsWithTheSameKeyApplyEachOperationOnlyOnce()
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Demo-Account", "demo");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GlobalTradeDbContext>();
        await db.Accounts.Where(account => account.Id == DemoAccount.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.BrlBalance, 1000m)
                .SetProperty(account => account.UsdAvailable, 500m)
                .SetProperty(account => account.UsdReserved, 0m));

        var exchange = new ExchangeRequest(100m);
        var exchanges = await Task.WhenAll(client.PostAsJsonAsync("/api/exchanges", exchange),
            client.PostAsJsonAsync("/api/exchanges", exchange));
        using var firstExchange = exchanges[0];
        using var secondExchange = exchanges[1];
        Assert.All(exchanges, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Equal(await firstExchange.Content.ReadFromJsonAsync<ExchangeResponse>(),
            await secondExchange.Content.ReadFromJsonAsync<ExchangeResponse>());
        using var conflictingExchange = await client.PostAsJsonAsync("/api/exchanges", new ExchangeRequest(200m));
        Assert.Equal(HttpStatusCode.Conflict, conflictingExchange.StatusCode);

        var buy = new CreateOrderRequest("AAPL", 0.5m);
        var orders = await Task.WhenAll(client.PostAsJsonAsync("/api/orders", buy),
            client.PostAsJsonAsync("/api/orders", buy));
        using var firstOrder = orders[0];
        using var secondOrder = orders[1];
        Assert.All(orders, response => Assert.Equal(HttpStatusCode.Accepted, response.StatusCode));
        Assert.Equal(firstOrder.Headers.Location, secondOrder.Headers.Location);
        var order = Assert.IsType<OrderResponse>(await firstOrder.Content.ReadFromJsonAsync<OrderResponse>());
        Assert.Equal(order, await secondOrder.Content.ReadFromJsonAsync<OrderResponse>());
        client.DefaultRequestHeaders.Add("X-Order-Origin", BuyOrders.WebPanelOrigin);
        using var retriedOrder = await client.PostAsJsonAsync("/api/orders", buy);
        Assert.Equal(HttpStatusCode.Accepted, retriedOrder.StatusCode);
        Assert.Equal(order, await retriedOrder.Content.ReadFromJsonAsync<OrderResponse>());
        using var conflictingOrder = await client.PostAsJsonAsync("/api/orders", buy with { Quantity = 1m });
        Assert.Equal(HttpStatusCode.Conflict, conflictingOrder.StatusCode);
        var queued = await db.OutboxMessages.SingleAsync(message => message.OrderId == order.Id);
        var eventData = Assert.IsType<OrderCreated>(JsonSerializer.Deserialize<OrderCreated>(queued.Payload, OrderMessaging.Json));
        Assert.Null(eventData.Origin);

        var account = Assert.IsType<AccountResponse>(await client.GetFromJsonAsync<AccountResponse>("/api/account"));
        Assert.Equal(10_000m, account.BrlBalance);
        Assert.Equal(419.90m, account.UsdAvailable);
        Assert.Equal(100m, account.UsdReserved);
    }
}
