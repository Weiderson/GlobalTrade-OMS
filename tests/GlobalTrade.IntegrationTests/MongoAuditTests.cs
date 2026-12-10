using GlobalTrade.Domain;
using GlobalTrade.Application;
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
        var created = new OrderAuditLog(orderId, Guid.NewGuid(), OrderStatus.Pending, now, null, BuyOrders.WebPanelOrigin);
        var rejected = new OrderAuditLog(orderId, Guid.NewGuid(), OrderStatus.Rejected, now.AddSeconds(2), "Limite.",
            BuyOrders.WebPanelOrigin);
        var legacy = new OrderAuditLog(Guid.NewGuid(), Guid.NewGuid(), OrderStatus.Pending, now, null);

        await audit.RecordAsync(rejected, CancellationToken.None);
        await audit.RecordAsync(created, CancellationToken.None);
        await audit.RecordAsync(rejected, CancellationToken.None);
        await audit.RecordAsync(created with { Reason = "Duplicata", Origin = null }, CancellationToken.None);
        await audit.RecordAsync(legacy, CancellationToken.None);

        var timeline = await audit.ListAsync(orderId, CancellationToken.None);
        Assert.Equal([created, rejected], timeline);
        Assert.Equal(legacy, Assert.Single(await audit.ListAsync(legacy.OrderId, CancellationToken.None)));
        Assert.Empty(await audit.ListAsync(Guid.NewGuid(), CancellationToken.None));
    }
}
