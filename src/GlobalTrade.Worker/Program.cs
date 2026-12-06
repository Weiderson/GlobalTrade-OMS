using GlobalTrade.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<OrderWorker>();

await builder.Build().RunAsync();
