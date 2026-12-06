using GlobalTrade.Domain;
using GlobalTrade.Infrastructure;
using GlobalTrade.Worker;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.AddSimpleConsole(options => options.IncludeScopes = true);
var mysql = builder.Configuration.GetConnectionString("MySql") ??
    throw new InvalidOperationException("Configure a variável ConnectionStrings__MySql.");
var rabbit = builder.Configuration.GetConnectionString("RabbitMq") ??
    throw new InvalidOperationException("Configure a variável ConnectionStrings__RabbitMq.");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<GlobalTradeDbContext>(options => options.UseMySQL(mysql));
builder.Services.AddScoped<MySqlOrderExecution>();
builder.Services.AddSingleton(new ConnectionFactory { Uri = new Uri(rabbit), AutomaticRecoveryEnabled = false });
builder.Services.AddHostedService<OrderWorker>();
builder.Services.AddSingleton<IMarketDataProvider, SimulatedMarketDataProvider>();
builder.Services.AddHostedService<MarketQuotesWorker>();

if (builder.Configuration.GetConnectionString("MongoDb") is { Length: > 0 } mongo)
{
    builder.Services.AddSingleton(new MongoOrderAuditRepository(mongo));
    builder.Services.AddHostedService<OrderAuditWorker>();
}

await builder.Build().RunAsync();
