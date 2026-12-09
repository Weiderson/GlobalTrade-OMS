using GlobalTrade.Application;
using GlobalTrade.Domain;
using System.Globalization;

namespace GlobalTrade.Api;

internal static class DemoAccountEndpoints
{
    public static void MapDemoAccountEndpoints(this WebApplication app)
    {
        var demo = app.MapGroup("/api").AddEndpointFilter(async (context, next) =>
        {
            var values = context.HttpContext.Request.Headers["X-Demo-Account"];
            if (values.Count != 1 || values[0] != "demo")
            {
                return Results.Problem(title: "Credencial de demonstração inválida.", statusCode: 401);
            }

            return await next(context);
        });

        demo.MapBuyOrderEndpoints();

        demo.MapGet("/account", GetAccountAsync)
            .Produces<AccountResponse>()
            .ProducesProblem(401)
            .ProducesProblem(404);

        demo.MapPost("/exchanges", ExchangeAsync)
            .Produces<ExchangeResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(401)
            .ProducesProblem(409)
            .ProducesProblem(415);
    }

    private static async Task<IResult> GetAccountAsync(
        IAccountRepository accounts, CancellationToken cancellationToken)
    {
        var account = await accounts.FindAsync(DemoAccount.Id, cancellationToken);
        if (account is null)
        {
            return Results.Problem(title: "Conta de demonstração não encontrada.", statusCode: 404);
        }

        return Results.Ok(new AccountResponse(
            account.Id, account.Name, account.BrlBalance, account.UsdAvailable, account.UsdReserved));
    }

    private static async Task<IResult> ExchangeAsync(
        ExchangeRequest request, HttpRequest httpRequest, DemoExchange service, IdempotentRequests requests,
        CancellationToken cancellationToken)
    {
        var exchange = DemoExchange.Quote(request.AmountBrl);
        if (exchange is null)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["amountBrl"] = ["Informe um valor em BRL com até duas casas decimais que converta em pelo menos USD 0,01."]
            }, title: "Valor de câmbio inválido.");
        }

        return await requests.ExecuteAsync<ExchangeResponse>(httpRequest, "exchange",
            request.AmountBrl.ToString("G29", CultureInfo.InvariantCulture),
            async () => await service.TryApplyAsync(exchange, cancellationToken)
                ? Results.Ok(exchange)
                : Results.Problem(title: "O saldo da conta não permite concluir esta conversão.", statusCode: 409),
            result => Results.Ok(result), cancellationToken);
    }
}
