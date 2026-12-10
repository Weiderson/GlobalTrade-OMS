using GlobalTrade.Api;
using GlobalTrade.Application;
using GlobalTrade.Domain;
using GlobalTrade.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    var problem = context.ProblemDetails;
    var status = problem.Status ?? context.HttpContext.Response.StatusCode;
    if (status != 500 && problem.Title is not null && problem.Title != ReasonPhrases.GetReasonPhrase(status)) return;

    problem.Title = status switch
    {
        400 => "Requisição inválida.",
        401 => "Autenticação necessária.",
        403 => "Acesso negado.",
        404 => "Recurso não encontrado.",
        405 => "Método HTTP não permitido.",
        409 => "Conflito ao processar a requisição.",
        415 => "Formato do corpo da requisição não suportado.",
        500 => "Erro interno do servidor.",
        503 => "Serviço temporariamente indisponível.",
        _ => "Não foi possível processar a requisição."
    };
});
var healthChecks = builder.Services.AddHealthChecks().AddMySql();
builder.Services.AddSignalR();

var mysql = builder.Configuration.GetConnectionString("MySql") ??
    throw new InvalidOperationException("Configure a variável ConnectionStrings__MySql.");
builder.Services.AddDbContext<GlobalTradeDbContext>(options => options.UseMySQL(mysql));
builder.Services.AddScoped<IdempotentRequests>();
builder.Services.AddScoped<MySqlAccountRepository>();
builder.Services.AddScoped<IAccountRepository>(services => services.GetRequiredService<MySqlAccountRepository>());
builder.Services.AddScoped<IAccountExchangeStore>(services => services.GetRequiredService<MySqlAccountRepository>());
builder.Services.AddScoped<DemoExchange>();
builder.Services.AddGlobalTradeMarketData(builder.Configuration);
builder.Services.AddScoped<MySqlOrders>();
builder.Services.AddScoped<IBuyOrderStore>(services => services.GetRequiredService<MySqlOrders>());
builder.Services.AddScoped<IOrderRepository>(services => services.GetRequiredService<MySqlOrders>());

if (builder.Configuration.GetConnectionString("RabbitMq") is { Length: > 0 } rabbit)
{
    builder.Services.AddSingleton(new ConnectionFactory { Uri = new Uri(rabbit), AutomaticRecoveryEnabled = false });
    builder.Services.AddHostedService<MarketEventRelay>();
    healthChecks.AddRabbitMq(HealthStatus.Degraded);
}

if (builder.Configuration.GetConnectionString("MongoDb") is { Length: > 0 } mongo)
{
    builder.Services.AddSingleton(new MongoOrderAuditRepository(mongo));
    builder.Services.AddSingleton<IOrderAuditRepository>(services => services.GetRequiredService<MongoOrderAuditRepository>());
    healthChecks.AddMongoDb(HealthStatus.Degraded);
}

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<GlobalTradeDbContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<MySqlAccountRepository>()
        .ReplenishLowDemoBalanceAsync(app.Lifetime.ApplicationStopping);
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use(MarketHub.ValidateDemoAsync);
app.UseSwagger();
app.UseSwaggerUI();

app.MapDemoAccountEndpoints();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = (context, report) => context.Response.WriteAsJsonAsync(new
    {
        status = report.Status.ToString(),
        dependencies = report.Entries.ToDictionary(entry => entry.Key, entry => entry.Value.Status.ToString())
    }, context.RequestAborted)
});
app.MapHub<MarketHub>(MarketHub.Path);

await app.RunAsync();

public partial class Program;
