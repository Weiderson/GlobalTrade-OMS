using GlobalTrade.Infrastructure;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace GlobalTrade.Api;

internal sealed class MySqlHealthCheck(GlobalTradeDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default) =>
        await db.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy();
}
