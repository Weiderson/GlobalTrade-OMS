using RabbitMQ.Client;

namespace GlobalTrade.Infrastructure;

public static class RabbitTopology
{
    public static async Task DeclareAsync(IChannel channel, CancellationToken token)
    {
        await channel.ExchangeDeclareAsync(OrderMessaging.Exchange, ExchangeType.Direct, durable: true,
            cancellationToken: token);
        await channel.ExchangeDeclareAsync(OrderMessaging.DeadLetterExchange, ExchangeType.Direct, durable: true,
            cancellationToken: token);

        await BindOrderQueueAsync(channel, OrderMessaging.ExecutionQueue, OrderMessaging.ExecutionFailedKey,
            [OrderMessaging.CreatedKey], token);
        await channel.QueueDeclareAsync(OrderMessaging.ExecutionQuarantineQueue, durable: true, exclusive: false,
            autoDelete: false, cancellationToken: token);
        await BindOrderQueueAsync(channel, OrderMessaging.StatusQueue, OrderMessaging.StatusFailedKey,
            [OrderMessaging.StatusKey], token);
        await BindOrderQueueAsync(channel, OrderMessaging.AuditQueue, OrderMessaging.AuditFailedKey,
            [OrderMessaging.CreatedKey, OrderMessaging.StatusKey], token);

        await channel.ExchangeDeclareAsync(OrderMessaging.QuotesExchange, ExchangeType.Direct, durable: true,
            cancellationToken: token);
        await channel.QueueDeclareAsync(OrderMessaging.QuotesQueue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-message-ttl"] = 10_000,
                ["x-max-length"] = 100
            }, cancellationToken: token);
        await channel.QueueBindAsync(OrderMessaging.QuotesQueue, OrderMessaging.QuotesExchange,
            OrderMessaging.QuotesKey, cancellationToken: token);
    }

    private static async Task BindOrderQueueAsync(IChannel channel, string queue, string deadLetterKey,
        string[] keys, CancellationToken token)
    {
        var deadLetters = queue + ".dlq";
        await channel.QueueDeclareAsync(deadLetters, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: token);
        await channel.QueueBindAsync(deadLetters, OrderMessaging.DeadLetterExchange, deadLetterKey,
            cancellationToken: token);
        await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = OrderMessaging.DeadLetterExchange,
                ["x-dead-letter-routing-key"] = deadLetterKey
            }, cancellationToken: token);

        foreach (var key in keys)
        {
            await channel.QueueBindAsync(queue, OrderMessaging.Exchange, key, cancellationToken: token);
        }
    }
}
