using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using Polly;
using Polly.Retry;
using RabbitMQ.Client;

namespace GlobalTrade.Infrastructure;

public abstract class RabbitEventConsumer(ConnectionFactory factory, ILogger logger, params string[] queues)
    : BackgroundService
{
    private static readonly ResiliencePipeline Retry = new ResiliencePipelineBuilder()
        .AddRetry(new RetryStrategyOptions
        {
            ShouldHandle = new PredicateBuilder().Handle<MongoException>().Handle<TimeoutException>().Handle<IOException>(),
            MaxRetryAttempts = 3,
            Delay = TimeSpan.FromMilliseconds(250),
            BackoffType = DelayBackoffType.Exponential
        }).Build();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
                await RabbitTopology.DeclareAsync(channel, stoppingToken);

                while (!stoppingToken.IsCancellationRequested)
                {
                    var received = false;
                    foreach (var queue in queues)
                    {
                        var delivery = await channel.BasicGetAsync(queue, autoAck: false, stoppingToken);
                        if (delivery is null) continue;

                        received = true;
                        await ProcessAsync(channel, delivery, stoppingToken);
                    }

                    if (!received) await Task.Delay(200, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Conexão do consumidor RabbitMQ interrompida. Filas {Queues}.", queues);
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
    }

    protected abstract ValueTask HandleAsync(BasicGetResult delivery, CancellationToken cancellationToken);

    protected static T Read<T>(BasicGetResult delivery) =>
        JsonSerializer.Deserialize<T>(delivery.Body.Span, OrderMessaging.Json)
        ?? throw new JsonException("Evento sem conteúdo.");

    protected static void ValidateMessageId(BasicGetResult delivery, Guid messageId)
    {
        if (messageId == Guid.Empty || !Guid.TryParse(delivery.BasicProperties.MessageId, out var publishedId) ||
            publishedId != messageId)
        {
            throw new JsonException("MessageId inválido.");
        }
    }

    private async Task ProcessAsync(IChannel channel, BasicGetResult delivery, CancellationToken cancellationToken)
    {
        try
        {
            await Retry.ExecuteAsync(token => HandleAsync(delivery, token), cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Evento {MessageId} rejeitado na rota {RoutingKey}.",
                delivery.BasicProperties.MessageId, delivery.RoutingKey);
            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, cancellationToken);
            return;
        }

        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
    }
}
