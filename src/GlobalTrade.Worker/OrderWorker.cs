using System.Text;
using System.Text.Json;
using GlobalTrade.Application;
using GlobalTrade.Infrastructure;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using Polly;
using Polly.Retry;
using RabbitMQ.Client;

namespace GlobalTrade.Worker;

public sealed class OrderWorker(
    IServiceScopeFactory scopes, ConnectionFactory factory, TimeProvider clock, ILogger<OrderWorker> logger)
    : BackgroundService
{
    private static readonly ResiliencePipeline Retry = new ResiliencePipelineBuilder()
        .AddRetry(new RetryStrategyOptions
        {
            ShouldHandle = new PredicateBuilder().Handle<MySqlException>().Handle<DbUpdateException>(),
            MaxRetryAttempts = 3,
            Delay = TimeSpan.FromMilliseconds(250),
            BackoffType = DelayBackoffType.Exponential
        })
        .Build();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                var options = new CreateChannelOptions(
                    publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);
                await using var channel = await connection.CreateChannelAsync(options, stoppingToken);
                await DeclareTopologyAsync(channel, stoppingToken);

                while (!stoppingToken.IsCancellationRequested)
                {
                    await PublishPendingAsync(channel, stoppingToken);
                    var delivery = await channel.BasicGetAsync(OrderMessaging.ExecutionQueue, autoAck: false, stoppingToken);
                    if (delivery is null)
                    {
                        await Task.Delay(TimeSpan.FromMilliseconds(500), stoppingToken);
                        continue;
                    }

                    await ProcessDeliveryAsync(channel, delivery, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Worker indisponível. Tentando conectar novamente.");
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
    }

    private async Task PublishPendingAsync(IChannel channel, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GlobalTradeDbContext>();
        var pending = await db.OutboxMessages.AsNoTracking().Where(entry => entry.PublishedAt == null)
            .OrderBy(entry => entry.CreatedAt).Take(32).ToListAsync(cancellationToken);

        foreach (var entry in pending)
        {
            using var logScope = logger.BeginScope(new Dictionary<string, object>
                { ["OrderId"] = entry.OrderId, ["MessageId"] = entry.Id });
            var properties = new BasicProperties
            {
                MessageId = entry.Id.ToString(),
                ContentType = "application/json",
                Persistent = true
            };

            await channel.BasicPublishAsync(OrderMessaging.Exchange, entry.RoutingKey, mandatory: true,
                properties, Encoding.UTF8.GetBytes(entry.Payload), cancellationToken);
            var now = clock.GetUtcNow().UtcDateTime;
            await db.OutboxMessages.Where(row => row.Id == entry.Id && row.PublishedAt == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.PublishedAt, now), cancellationToken);
            logger.LogInformation("Evento {RoutingKey} confirmado pelo RabbitMQ.", entry.RoutingKey);
        }
    }

    private async Task ProcessDeliveryAsync(IChannel channel, BasicGetResult delivery, CancellationToken cancellationToken)
    {
        OrderCreated? message = null;
        try
        {
            message = JsonSerializer.Deserialize<OrderCreated>(delivery.Body.Span, OrderMessaging.Json);
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Evento inválido {MessageId}.", delivery.BasicProperties.MessageId);
        }

        if (message is null || message.OrderId == Guid.Empty || message.AccountId == Guid.Empty ||
            message.MessageId == Guid.Empty || !Guid.TryParse(delivery.BasicProperties.MessageId, out var envelopeId) ||
            envelopeId != message.MessageId)
        {
            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, cancellationToken);
            return;
        }

        using var logScope = logger.BeginScope(new Dictionary<string, object>
            { ["OrderId"] = message.OrderId, ["MessageId"] = message.MessageId });
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            await Retry.ExecuteAsync(async token =>
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<MySqlOrderExecution>().ProcessAsync(message, token);
            }, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "Processamento falhou. Evento enviado à fila de mensagens com falha.");
            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, cancellationToken);
            return;
        }

        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
        logger.LogInformation("Evento de ordem processado.");
    }

    private static async Task DeclareTopologyAsync(IChannel channel, CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(OrderMessaging.Exchange, ExchangeType.Direct, durable: true,
            cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(OrderMessaging.DeadLetterExchange, ExchangeType.Direct, durable: true,
            cancellationToken: cancellationToken);

        await BindQueueAsync(channel, OrderMessaging.ExecutionQueue, OrderMessaging.CreatedKey,
            OrderMessaging.ExecutionFailedKey, cancellationToken);
        await BindQueueAsync(channel, OrderMessaging.StatusQueue, OrderMessaging.StatusKey,
            OrderMessaging.StatusFailedKey, cancellationToken);
    }

    private static async Task BindQueueAsync(IChannel channel, string queue, string key, string deadLetterKey,
        CancellationToken cancellationToken)
    {
        var deadLetters = queue + ".dlq";
        await channel.QueueDeclareAsync(deadLetters, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(deadLetters, OrderMessaging.DeadLetterExchange, deadLetterKey,
            cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = OrderMessaging.DeadLetterExchange,
                ["x-dead-letter-routing-key"] = deadLetterKey
            }, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(queue, OrderMessaging.Exchange, key, cancellationToken: cancellationToken);
    }
}
