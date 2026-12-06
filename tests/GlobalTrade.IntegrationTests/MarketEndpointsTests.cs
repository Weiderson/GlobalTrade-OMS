using System.Net;
using System.Net.Http.Json;
using GlobalTrade.Application;
using GlobalTrade.Domain;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GlobalTrade.IntegrationTests;

public sealed partial class DemoAccountTests
{
    [Fact]
    public async Task SignalRNegotiationRequiresExactlyOneDemoIdentity()
    {
        using var client = app.CreateClient();
        const string endpoint = "/hubs/market/negotiate?negotiateVersion=1";

        using var missing = await client.PostAsync(endpoint, null);
        using var repeated = await client.PostAsync(endpoint + "&demoAccount=demo&demoAccount=demo", null);
        using var valid = await client.PostAsync(endpoint + "&demoAccount=demo", null);

        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, repeated.StatusCode);
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
    }

    [Fact]
    public async Task AuditOnlyReturnsHistoryForAnExistingOrder()
    {
        using var withAudit = app.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IOrderAuditRepository, SampleAudit>()));
        using var client = withAudit.CreateClient();
        client.DefaultRequestHeaders.Add("X-Demo-Account", "demo");

        using var missing = await client.GetAsync($"/api/orders/{Guid.NewGuid()}/audit");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var response = await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest("AMZN", 0.0001m));
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var order = Assert.IsType<OrderResponse>(await response.Content.ReadFromJsonAsync<OrderResponse>());
        var entries = await client.GetFromJsonAsync<OrderAuditEntryResponse[]>($"/api/orders/{order.Id}/audit");

        var entry = Assert.Single(Assert.IsType<OrderAuditEntryResponse[]>(entries));
        Assert.Equal(OrderStatus.Pending, entry.Status);
        Assert.Equal(order.Id, entry.MessageId);
    }

    private sealed class SampleAudit : IOrderAuditRepository
    {
        public Task<IReadOnlyList<OrderAuditLog>> ListAsync(Guid orderId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<OrderAuditLog>>(
                [new OrderAuditLog(orderId, orderId, OrderStatus.Pending, DateTimeOffset.UnixEpoch, null)]);
    }
}
