using GlobalTrade.Api;
using GlobalTrade.Application;
using GlobalTrade.Domain;
using GlobalTrade.Infrastructure;
using Microsoft.EntityFrameworkCore;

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

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<GlobalTradeDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSwagger();
app.UseSwaggerUI();

app.MapDemoAccountEndpoints();
app.MapHealthChecks("/health");
app.MapHub<MarketHub>("/hubs/market");

await app.RunAsync();

public partial class Program;
