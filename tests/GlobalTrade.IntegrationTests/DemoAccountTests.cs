using System.Net;
using System.Net.Http.Json;
using GlobalTrade.Application;
using GlobalTrade.Domain;
using GlobalTrade.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MySql.Data.MySqlClient;
using Xunit;

namespace GlobalTrade.IntegrationTests;

public sealed partial class DemoAccountTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> app;

    public DemoAccountTests(WebApplicationFactory<Program> factory)
    {
        const string setting = "GLOBALTRADE_TEST_MYSQL";
        var value = Environment.GetEnvironmentVariable(setting)
            ?? throw new InvalidOperationException($"Configure {setting} com o banco globaltrade_tests.");
        var connection = new MySqlConnectionStringBuilder(value);
        if (connection.Database != "globaltrade_tests")
        {
            throw new InvalidOperationException("Os testes exigem um banco isolado chamado globaltrade_tests.");
        }

        app = factory.WithWebHostBuilder(host => host.UseSetting("ConnectionStrings:MySql", connection.ConnectionString));
    }

    [Fact]
    public async Task AccountAndExchangeRequireTheDemoHeader()
    {
        using var client = app.CreateClient();

        using var account = await client.GetAsync("/api/account");
        using var exchange = await client.PostAsJsonAsync("/api/exchanges", new ExchangeRequest(5m));

        Assert.Equal(HttpStatusCode.Unauthorized, account.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, exchange.StatusCode);

        client.DefaultRequestHeaders.Add("X-Demo-Account", ["demo", "demo"]);
        using var repeatedHeader = await client.GetAsync("/api/account");
        Assert.Equal(HttpStatusCode.Unauthorized, repeatedHeader.StatusCode);
    }

    [Fact]
    public async Task ExchangeUpdatesBothBalancesAndRejectsConcurrentOverspending()
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Demo-Account", "demo");

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GlobalTradeDbContext>();
            // This database is dedicated to these tests so the flow is repeatable.
            await db.Accounts.Where(account => account.Id == DemoAccount.Id)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(account => account.BrlBalance, 10_000m)
                    .SetProperty(account => account.UsdAvailable, 500m)
                    .SetProperty(account => account.UsdReserved, 0m));
        }

        var starting = await client.GetFromJsonAsync<AccountResponse>("/api/account");
        Assert.Equal(new AccountResponse(DemoAccount.Id, "Investidor Demo", 10_000m, 500m, 0m), starting);

        using var invalid = await client.PostAsJsonAsync("/api/exchanges", new ExchangeRequest(1.001m));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var request = new ExchangeRequest(7_000m);
        var responses = await Task.WhenAll(
            client.PostAsJsonAsync("/api/exchanges", request),
            client.PostAsJsonAsync("/api/exchanges", request));

        using var first = responses[0];
        using var second = responses[1];
        var success = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(new ExchangeResponse(7_000m, 0.20m, 0.005m, 1_393m),
            await success.Content.ReadFromJsonAsync<ExchangeResponse>());

        var final = await client.GetFromJsonAsync<AccountResponse>("/api/account");
        Assert.Equal(new AccountResponse(DemoAccount.Id, "Investidor Demo", 3_000m, 1_893m, 0m), final);
    }
}
