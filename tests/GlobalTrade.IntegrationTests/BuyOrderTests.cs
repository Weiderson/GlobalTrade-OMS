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
    public async Task RepeatedDeadLetterRecoveryReleasesTheReservationAndRecordsOneRejection()
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Demo-Account", "demo");
        client.DefaultRequestHeaders.Add("X-Order-Origin", BuyOrders.WebPanelOrigin);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GlobalTradeDbContext>();
        await db.Accounts.Where(account => account.Id == DemoAccount.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.UsdAvailable, 200m)
                .SetProperty(account => account.UsdReserved, 0m));

        using var accepted = await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest("AAPL", 0.5m));
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        var order = Assert.IsType<OrderResponse>(await accepted.Content.ReadFromJsonAsync<OrderResponse>());
        var original = await db.OutboxMessages.SingleAsync(entry => entry.OrderId == order.Id);
        var message = Assert.IsType<OrderCreated>(JsonSerializer.Deserialize<OrderCreated>(original.Payload, OrderMessaging.Json));
        var execution = new MySqlOrderExecution(db, TimeProvider.System);
        await execution.RejectFailedAsync(message, CancellationToken.None);
        await execution.RejectFailedAsync(message, CancellationToken.None);
        await execution.ProcessAsync(message, CancellationToken.None);

        var balance = Assert.IsType<AccountResponse>(await client.GetFromJsonAsync<AccountResponse>("/api/account"));
        Assert.Equal(200m, balance.UsdAvailable);
        Assert.Equal(0m, balance.UsdReserved);
        var updated = await client.GetFromJsonAsync<OrderResponse>($"/api/orders/{order.Id}");
        Assert.Equal(OrderStatus.Rejected, updated?.Status);
        var statusEvent = await db.OutboxMessages.SingleAsync(entry => entry.OrderId == order.Id &&
            entry.RoutingKey == OrderMessaging.StatusKey);
        var update = Assert.IsType<OrderStatusChanged>(JsonSerializer.Deserialize<OrderStatusChanged>(statusEvent.Payload, OrderMessaging.Json));
        Assert.Equal(OrderStatus.Rejected, update.Status);
        Assert.Equal(BuyOrders.WebPanelOrigin, update.Origin);
        Assert.Equal("A execução falhou após as tentativas de processamento.", update.Reason);
        Assert.Equal(1, await db.ProcessedMessages.CountAsync(entry => entry.Id == message.MessageId));
    }

    [Fact]
    public async Task OneConcurrentBuyReservesFundsAndRedeliveryExecutesOnlyOnce()
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Demo-Account", "demo");
        client.DefaultRequestHeaders.Add("X-Order-Origin", BuyOrders.WebPanelOrigin);
        await using var verification = app.Services.CreateAsyncScope();
        var db = verification.ServiceProvider.GetRequiredService<GlobalTradeDbContext>();
        await db.Accounts.Where(entry => entry.Id == DemoAccount.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(entry => entry.UsdAvailable, 200m)
                .SetProperty(entry => entry.UsdReserved, 0m));

        var positionBefore = await db.Positions.Where(entry => entry.AccountId == DemoAccount.Id && entry.Symbol == "AAPL")
            .Select(entry => entry.Quantity).SingleOrDefaultAsync();
        var request = new CreateOrderRequest("AAPL", 0.75m);
        var responses = await Task.WhenAll(
            client.PostAsJsonAsync("/api/orders", request), client.PostAsJsonAsync("/api/orders", request));
        using var first = responses[0];
        using var second = responses[1];
        var accepted = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Accepted);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        var order = Assert.IsType<OrderResponse>(await accepted.Content.ReadFromJsonAsync<OrderResponse>());
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(150m, order.ReservedUsd);
        Assert.Equal($"/api/orders/{order.Id}", accepted.Headers.Location?.OriginalString);

        var balance = Assert.IsType<AccountResponse>(await client.GetFromJsonAsync<AccountResponse>("/api/account"));
        Assert.Equal(50m, balance.UsdAvailable);
        Assert.Equal(150m, balance.UsdReserved);
        var queued = await db.OutboxMessages.AsNoTracking()
            .SingleAsync(entry => entry.OrderId == order.Id && entry.RoutingKey == OrderMessaging.CreatedKey);
        Assert.Null(queued.PublishedAt);
        var message = Assert.IsType<OrderCreated>(JsonSerializer.Deserialize<OrderCreated>(queued.Payload, OrderMessaging.Json));
        Assert.Equal(BuyOrders.WebPanelOrigin, message.Origin);

        async Task ProcessAsync()
        {
            await using var delivery = app.Services.CreateAsyncScope();
            var session = delivery.ServiceProvider.GetRequiredService<GlobalTradeDbContext>();
            await new MySqlOrderExecution(session, TimeProvider.System).ProcessAsync(message, CancellationToken.None);
        }

        await Task.WhenAll(ProcessAsync(), ProcessAsync());

        var executed = await client.GetFromJsonAsync<OrderResponse>($"/api/orders/{order.Id}");
        Assert.Equal(OrderStatus.Executed, executed?.Status);
        var balanceAfter = Assert.IsType<AccountResponse>(await client.GetFromJsonAsync<AccountResponse>("/api/account"));
        Assert.Equal(50m, balanceAfter.UsdAvailable);
        Assert.Equal(0m, balanceAfter.UsdReserved);
        Assert.Equal(positionBefore + 0.75m, await db.Positions
            .Where(entry => entry.AccountId == DemoAccount.Id && entry.Symbol == "AAPL")
            .Select(entry => entry.Quantity).SingleAsync());
        Assert.Equal(1, await db.ProcessedMessages.CountAsync(entry => entry.Id == message.MessageId));
        var completed = await db.OutboxMessages.SingleAsync(entry => entry.OrderId == order.Id &&
            entry.RoutingKey == OrderMessaging.StatusKey);
        var update = Assert.IsType<OrderStatusChanged>(JsonSerializer.Deserialize<OrderStatusChanged>(completed.Payload, OrderMessaging.Json));
        Assert.Equal(BuyOrders.WebPanelOrigin, update.Origin);
        var listed = await client.GetFromJsonAsync<OrderResponse[]>("/api/orders");
        Assert.Contains(listed!, entry => entry.Id == order.Id && entry.Status == OrderStatus.Executed);
    }

    [Fact]
    public async Task BuyOrderReleasesReservationWhenPositionCannotGrow()
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Demo-Account", "demo");
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GlobalTradeDbContext>();
        await db.Accounts.Where(entry => entry.Id == DemoAccount.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(entry => entry.UsdAvailable, 200m)
                .SetProperty(entry => entry.UsdReserved, 0m));
        await db.Positions.Where(entry => entry.AccountId == DemoAccount.Id && entry.Symbol == "NVDA")
            .ExecuteDeleteAsync();
        db.Positions.Add(new Position(DemoAccount.Id, "NVDA", BuyOrders.MaxPositionQuantity));
        await db.SaveChangesAsync();

        using var accepted = await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest("NVDA", 0.5m));
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        var order = Assert.IsType<OrderResponse>(await accepted.Content.ReadFromJsonAsync<OrderResponse>());
        var outbox = await db.OutboxMessages.AsNoTracking().SingleAsync(entry => entry.OrderId == order.Id);
        var message = Assert.IsType<OrderCreated>(JsonSerializer.Deserialize<OrderCreated>(outbox.Payload, OrderMessaging.Json));
        Assert.Null(message.Origin);
        db.ChangeTracker.Clear();
        await new MySqlOrderExecution(db, TimeProvider.System).ProcessAsync(message, CancellationToken.None);

        var updated = await client.GetFromJsonAsync<OrderResponse>($"/api/orders/{order.Id}");
        Assert.Equal(OrderStatus.Rejected, updated?.Status);
        var balance = Assert.IsType<AccountResponse>(await client.GetFromJsonAsync<AccountResponse>("/api/account"));
        Assert.Equal(200m, balance.UsdAvailable);
        Assert.Equal(0m, balance.UsdReserved);
    }

    [Theory]
    [InlineData("Outro")]
    [InlineData("WebPanel, WebPanel")]
    public async Task BuyOrderRejectsAnInvalidOrRepeatedOrigin(string origin)
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Demo-Account", "demo");
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Order-Origin", origin);

        using var response = await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest("AAPL", 0.5m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
