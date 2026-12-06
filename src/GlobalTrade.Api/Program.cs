using GlobalTrade.Api;
using GlobalTrade.Application;
using GlobalTrade.Domain;
using GlobalTrade.Infrastructure;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks().AddCheck<MySqlHealthCheck>("mysql");
builder.Services.AddSignalR();

var mysql = builder.Configuration.GetConnectionString("MySql") ??
    throw new InvalidOperationException("Configure a variável ConnectionStrings__MySql.");
builder.Services.AddDbContext<GlobalTradeDbContext>(options => options.UseMySQL(mysql));
builder.Services.AddScoped<MySqlAccountRepository>();
builder.Services.AddScoped<IAccountRepository>(services => services.GetRequiredService<MySqlAccountRepository>());
builder.Services.AddScoped<IAccountExchangeStore>(services => services.GetRequiredService<MySqlAccountRepository>());
builder.Services.AddScoped<DemoExchange>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IMarketDataProvider, SimulatedMarketDataProvider>();
builder.Services.AddScoped<MySqlOrders>();
builder.Services.AddScoped<IBuyOrderStore>(services => services.GetRequiredService<MySqlOrders>());
builder.Services.AddScoped<IOrderRepository>(services => services.GetRequiredService<MySqlOrders>());

if (builder.Configuration.GetConnectionString("RabbitMq") is { Length: > 0 } rabbit)
{
    builder.Services.AddSingleton(new ConnectionFactory { Uri = new Uri(rabbit), AutomaticRecoveryEnabled = false });
    builder.Services.AddHostedService<MarketEventRelay>();
}

if (builder.Configuration.GetConnectionString("MongoDb") is { Length: > 0 } mongo)
{
    builder.Services.AddSingleton<IOrderAuditRepository>(new MongoOrderAuditRepository(mongo));
}

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<GlobalTradeDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use(MarketHub.ValidateDemoAsync);
app.UseSwagger();
app.UseSwaggerUI();

app.MapDemoAccountEndpoints();
app.MapHealthChecks("/health");
app.MapHub<MarketHub>(MarketHub.Path);

await app.RunAsync();

public partial class Program;
