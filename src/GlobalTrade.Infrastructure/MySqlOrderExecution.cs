using System.Data;
using System.Text.Json;
using GlobalTrade.Application;
using GlobalTrade.Domain;
using Microsoft.EntityFrameworkCore;

namespace GlobalTrade.Infrastructure;

public sealed class MySqlOrderExecution(GlobalTradeDbContext db, TimeProvider clock)
{
    public Task ProcessAsync(OrderCreated message, CancellationToken cancellationToken) =>
        CompleteAsync(message, null, cancellationToken);

    public Task RejectFailedAsync(OrderCreated message, CancellationToken cancellationToken) =>
        CompleteAsync(message, "A execução falhou após as tentativas de processamento.", cancellationToken);

    private async Task CompleteAsync(OrderCreated message, string? rejectionReason, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        if (await db.ProcessedMessages.AnyAsync(entry => entry.Id == message.MessageId, cancellationToken)) return;

        // Uma reentrega aguarda a primeira transação e então deixa de encontrar a ordem como pendente.
        var claimedStatus = rejectionReason is null ? OrderStatus.Executed : OrderStatus.Rejected;
        var claimed = await db.Orders.Where(order => order.Id == message.OrderId &&
                order.AccountId == message.AccountId && order.Status == OrderStatus.Pending)
            .ExecuteUpdateAsync(setters => setters.SetProperty(order => order.Status, claimedStatus),
                cancellationToken);
        if (claimed == 0) return;

        var order = await db.Orders.AsNoTracking().SingleAsync(entry => entry.Id == message.OrderId, cancellationToken);

        // Bloqueia a linha da conta durante a leitura e a atualização da posição.
        var account = await db.Accounts.Where(entry => entry.Id == order.AccountId && entry.UsdReserved >= order.ReservedUsd)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(entry => entry.UsdReserved, entry => entry.UsdReserved - order.ReservedUsd), cancellationToken);
        if (account != 1) throw new InvalidOperationException("Reserva da ordem não encontrada.");

        Position? position = null;
        if (rejectionReason is null)
        {
            position = await db.Positions.AsNoTracking()
                .SingleOrDefaultAsync(entry => entry.AccountId == order.AccountId && entry.Symbol == order.Symbol,
                    cancellationToken);
        }

        var quantity = (position?.Quantity ?? 0m) + order.Quantity;
        if (quantity > BuyOrders.MaxPositionQuantity) rejectionReason ??= "Limite da posição atingido.";
        var status = rejectionReason is null ? OrderStatus.Executed : OrderStatus.Rejected;
        if (status == OrderStatus.Rejected)
        {
            if (claimedStatus != status)
            {
                await db.Orders.Where(entry => entry.Id == order.Id)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(entry => entry.Status, status), cancellationToken);
            }
            await db.Accounts.Where(entry => entry.Id == order.AccountId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(entry => entry.UsdAvailable, entry => entry.UsdAvailable + order.ReservedUsd),
                    cancellationToken);
        }
        else if (position is null)
        {
            db.Positions.Add(new Position(order.AccountId, order.Symbol, quantity));
        }
        else
        {
            db.Positions.Update(position with { Quantity = quantity });
        }

        var now = clock.GetUtcNow();
        var update = new OrderStatusChanged(Guid.NewGuid(), order.Id, order.AccountId, status, now, rejectionReason,
            message.Origin);
        db.ProcessedMessages.Add(new ProcessedMessage(message.MessageId, order.Id, now.UtcDateTime));
        db.OutboxMessages.Add(new OutboxMessage(update.MessageId, order.Id, OrderMessaging.StatusKey,
            JsonSerializer.Serialize(update, OrderMessaging.Json), now.UtcDateTime, null));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
