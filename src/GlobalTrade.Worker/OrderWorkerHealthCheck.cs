using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace GlobalTrade.Worker;

internal sealed class OrderWorkerHealthCheck : IHealthCheck
{
    public volatile bool IsReady;

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken) =>
        Task.FromResult(IsReady ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy());
}
