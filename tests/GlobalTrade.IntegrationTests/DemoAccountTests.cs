using System.Net;
using System.Net.Http.Json;
using System.Text;
using GlobalTrade.Application;
using GlobalTrade.Domain;
using GlobalTrade.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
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
    public async Task FrameworkAndValidationErrorsUseBrazilianPortuguese()
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Demo-Account", "demo");

        using var malformedBody = new StringContent("{", Encoding.UTF8, "application/json");
        using var malformed = await client.PostAsync("/api/exchanges", malformedBody);
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal("application/problem+json", malformed.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Requisição inválida.", (await malformed.Content.ReadFromJsonAsync<ProblemDetails>())?.Title);

        using var unsupportedBody = new StringContent("10");
        using var unsupported = await client.PostAsync("/api/exchanges", unsupportedBody);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, unsupported.StatusCode);
        Assert.Equal("Formato do corpo da requisição não suportado.",
            (await unsupported.Content.ReadFromJsonAsync<ProblemDetails>())?.Title);

        using var invalid = await client.PostAsJsonAsync("/api/exchanges", new ExchangeRequest(1.001m));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var validation = await invalid.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(validation);
        Assert.Equal("Valor de câmbio inválido.", validation.Title);
        Assert.Equal("Informe um valor em BRL com até duas casas decimais que converta em pelo menos USD 0,01.",
            Assert.Single(validation.Errors["amountBrl"]));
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

        await SetExchangeBalancesAsync(10_000m, 500m, 0m);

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

    [Theory]
    [InlineData(900000, 1000)]
    [InlineData(900001, 10000)]
    public async Task ExchangeRefillsOnlyBelowOneThousandReais(int amountInCents, int expectedBrl)
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Demo-Account", "demo");
        await SetExchangeBalancesAsync(10_000m, 500m, 25m);

        using var response = await client.PostAsJsonAsync("/api/exchanges", new ExchangeRequest(amountInCents / 100m));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var account = await client.GetFromJsonAsync<AccountResponse>("/api/account");
        Assert.Equal(new AccountResponse(DemoAccount.Id, "Investidor Demo", expectedBrl, 2_291m, 25m), account);
    }

    [Fact]
    public async Task ConcurrentExchangesRefillOnceAtTheThreshold()
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Demo-Account", "demo");
        await SetExchangeBalancesAsync(1_000m, 500m, 25m);

        var request = new ExchangeRequest(500m);
        var responses = await Task.WhenAll(client.PostAsJsonAsync("/api/exchanges", request),
            client.PostAsJsonAsync("/api/exchanges", request));
        using var first = responses[0];
        using var second = responses[1];
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));

        var account = await client.GetFromJsonAsync<AccountResponse>("/api/account");
        Assert.Equal(new AccountResponse(DemoAccount.Id, "Investidor Demo", 9_500m, 699m, 25m), account);
    }

    [Fact]
    public async Task StartupRefillsAnExistingEmptyDemoBalance()
    {
        await SetExchangeBalancesAsync(0m, 750m, 25m);

        await using var restarted = app.WithWebHostBuilder(_ => { });
        using var client = restarted.CreateClient();
        client.DefaultRequestHeaders.Add("X-Demo-Account", "demo");

        var account = await client.GetFromJsonAsync<AccountResponse>("/api/account");
        Assert.Equal(new AccountResponse(DemoAccount.Id, "Investidor Demo", 10_000m, 750m, 25m), account);
    }

    private async Task SetExchangeBalancesAsync(decimal brl, decimal usd, decimal reserved)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GlobalTradeDbContext>();
        await db.Accounts.Where(account => account.Id == DemoAccount.Id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(account => account.BrlBalance, brl)
                .SetProperty(account => account.UsdAvailable, usd)
                .SetProperty(account => account.UsdReserved, reserved));
    }
}
