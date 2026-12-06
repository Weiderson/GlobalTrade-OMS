using GlobalTrade.Domain;
using GlobalTrade.Infrastructure;
using MongoDB.Driver;
using Xunit;

namespace GlobalTrade.IntegrationTests;

public sealed class MongoAuditTests
{
    [Fact]
    public async Task RecordsOnceAndReturnsTimelineInEventOrder()
    {
        const string setting = "GLOBALTRADE_TEST_MONGO";
        var connection = Environment.GetEnvironmentVariable(setting)
            ?? throw new InvalidOperationException($"Configure {setting} com o banco globaltrade_audit_tests.");
        if (new MongoUrl(connection).DatabaseName != "globaltrade_audit_tests")
        {
            throw new InvalidOperationException("Os testes exigem um banco globaltrade_audit_tests isolado.");
        }

        var audit = new MongoOrderAuditRepository(connection);
        var orderId = Guid.NewGuid();
        var now = DateTimeOffset.UnixEpoch;
        var created = new OrderAuditLog(orderId, Guid.NewGuid(), OrderStatus.Pending, now, null);
        var rejected = new OrderAuditLog(orderId, Guid.NewGuid(), OrderStatus.Rejected, now.AddSeconds(2), "Limite.");

        await audit.RecordAsync(rejected, CancellationToken.None);
        await audit.RecordAsync(created, CancellationToken.None);
        await audit.RecordAsync(rejected, CancellationToken.None);
        await audit.RecordAsync(created with { Reason = "Duplicata" }, CancellationToken.None);

        var timeline = await audit.ListAsync(orderId, CancellationToken.None);
        Assert.Equal([created, rejected], timeline);
        Assert.Empty(await audit.ListAsync(Guid.NewGuid(), CancellationToken.None));
    }
}
