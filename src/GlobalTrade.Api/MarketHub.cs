using GlobalTrade.Domain;
using Microsoft.AspNetCore.SignalR;

namespace GlobalTrade.Api;

public sealed class MarketHub : Hub
{
    internal const string Path = "/hubs/market";
    internal static string DemoGroup => DemoAccount.Id.ToString("D");

    public override Task OnConnectedAsync() =>
        Groups.AddToGroupAsync(Context.ConnectionId, DemoGroup, Context.ConnectionAborted);

    internal static Task ValidateDemoAsync(HttpContext context, RequestDelegate next)
    {
        if (!context.Request.Path.StartsWithSegments(Path)) return next(context);

        var account = context.Request.Query["demoAccount"];
        return account.Count == 1 && account[0] == "demo"
            ? next(context)
            : Results.Problem(title: "Credencial de demonstração inválida.", statusCode: 401).ExecuteAsync(context);
    }
}
