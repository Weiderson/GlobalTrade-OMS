namespace GlobalTrade.Worker;

public sealed class OrderWorker(ILogger<OrderWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Worker iniciado. O consumidor de ordens ainda não foi configurado.");
        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }
}
