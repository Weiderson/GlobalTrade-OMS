using GlobalTrade.Domain;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace GlobalTrade.Infrastructure;

public sealed class MongoOrderAuditRepository : IOrderAuditRepository
{
    private readonly IMongoCollection<AuditDocument> entries;

    public MongoOrderAuditRepository(string connectionString)
    {
        var url = new MongoUrl(connectionString);
        var database = url.DatabaseName ?? throw new ArgumentException("O URI do MongoDB precisa incluir o banco.");
        var settings = MongoClientSettings.FromUrl(url);
        settings.ServerSelectionTimeout = TimeSpan.FromSeconds(3);
        entries = new MongoClient(settings).GetDatabase(database).GetCollection<AuditDocument>("order_audit");
    }

    internal Task PingAsync(CancellationToken cancellationToken) =>
        entries.Database.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1),
            cancellationToken: cancellationToken);

    public async Task RecordAsync(OrderAuditLog entry, CancellationToken token)
    {
        var id = entry.MessageId.ToString("D");
        var filter = Builders<AuditDocument>.Filter.Eq(document => document.MessageId, id);
        var insert = Builders<AuditDocument>.Update
            .SetOnInsert(document => document.OrderId, entry.OrderId.ToString("D"))
            .SetOnInsert(document => document.Status, entry.Status.ToString())
            .SetOnInsert(document => document.OccurredAt, entry.OccurredAt.UtcDateTime)
            .SetOnInsert(document => document.Reason, entry.Reason);
        if (entry.Origin is { } origin)
        {
            insert = insert.SetOnInsert(document => document.Origin, origin);
        }
        await entries.UpdateOneAsync(filter, insert, new UpdateOptions { IsUpsert = true }, token);
    }

    public async Task<IReadOnlyList<OrderAuditLog>> ListAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var key = orderId.ToString("D");
        var documents = await entries.Find(document => document.OrderId == key).ToListAsync(cancellationToken);
        return documents.Select(document => new OrderAuditLog(orderId, Guid.Parse(document.MessageId),
                Enum.Parse<OrderStatus>(document.Status), document.OccurredAt, document.Reason, document.Origin))
            .OrderBy(entry => entry.OccurredAt)
            .ThenBy(entry => entry.Status == OrderStatus.Pending ? 0 : 1)
            .ThenBy(entry => entry.MessageId)
            .ToArray();
    }

    private sealed class AuditDocument
    {
        [BsonId]
        public string MessageId { get; init; } = string.Empty;
        public string OrderId { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;
        public DateTime OccurredAt { get; init; }
        public string? Reason { get; init; }
        public string? Origin { get; init; }
    }
}
