using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using RabbitMQ.Client;

namespace GlobalTrade.Infrastructure;

public static class DependencyHealthChecks
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public static IHealthChecksBuilder AddMySql(this IHealthChecksBuilder checks) =>
        checks.AddCheck<MySqlCheck>("mysql", timeout: Timeout);

    public static IHealthChecksBuilder AddRabbitMq(this IHealthChecksBuilder checks, HealthStatus failureStatus) =>
        checks.AddCheck<RabbitMqCheck>("rabbitmq", failureStatus, timeout: Timeout);

    public static IHealthChecksBuilder AddMongoDb(this IHealthChecksBuilder checks, HealthStatus failureStatus) =>
        checks.AddCheck<MongoDbCheck>("mongodb", failureStatus, timeout: Timeout);

    private sealed class MySqlCheck(GlobalTradeDbContext db) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken) =>
            await db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : new HealthCheckResult(context.Registration.FailureStatus);
    }

    private sealed class RabbitMqCheck(ConnectionFactory factory) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
        {
            await using var connection = await factory.CreateConnectionAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
    }

    private sealed class MongoDbCheck(MongoOrderAuditRepository repository) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
        {
            await repository.PingAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
    }
}
