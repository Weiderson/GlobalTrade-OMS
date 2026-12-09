using GlobalTrade.Infrastructure;
using GlobalTrade.Worker;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);
if (string.IsNullOrEmpty(builder.Configuration["urls"]) && string.IsNullOrEmpty(builder.Configuration["HTTP_PORTS"]))
{
    builder.WebHost.UseUrls("http://localhost:8081");
}
builder.Logging.AddSimpleConsole(options => options.IncludeScopes = true);
var mysql = builder.Configuration.GetConnectionString("MySql") ??
    throw new InvalidOperationException("Configure a variável ConnectionStrings__MySql.");
var rabbit = builder.Configuration.GetConnectionString("RabbitMq") ??
    throw new InvalidOperationException("Configure a variável ConnectionStrings__RabbitMq.");

builder.Services.AddGlobalTradeMarketData(builder.Configuration);
builder.Services.AddDbContext<GlobalTradeDbContext>(options => options.UseMySQL(mysql));
builder.Services.AddScoped<MySqlOrderExecution>();
builder.Services.AddSingleton<OrderWorkerHealthCheck>();
var healthChecks = builder.Services.AddHealthChecks().AddMySql().AddRabbitMq(HealthStatus.Unhealthy);
healthChecks.Add(new HealthCheckRegistration("order-worker",
    services => services.GetRequiredService<OrderWorkerHealthCheck>(), HealthStatus.Unhealthy, tags: null));
builder.Services.AddSingleton(new ConnectionFactory { Uri = new Uri(rabbit), AutomaticRecoveryEnabled = false });
builder.Services.AddHostedService<OrderWorker>();
builder.Services.AddHostedService<MarketQuotesWorker>();

if (builder.Configuration.GetConnectionString("MongoDb") is { Length: > 0 } mongo)
{
    builder.Services.AddSingleton(new MongoOrderAuditRepository(mongo));
    builder.Services.AddHostedService<OrderAuditWorker>();
    healthChecks.AddMongoDb(HealthStatus.Unhealthy);
}

var app = builder.Build();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health");
await app.RunAsync();
