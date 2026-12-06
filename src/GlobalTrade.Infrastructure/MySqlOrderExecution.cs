using System.Data;
using System.Text.Json;
using GlobalTrade.Application;
using GlobalTrade.Domain;
using Microsoft.EntityFrameworkCore;

namespace GlobalTrade.Infrastructure;

public sealed class MySqlOrderExecution(GlobalTradeDbContext db, TimeProvider clock)
{
    public async Task ProcessAsync(OrderCreated message, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        if (await db.ProcessedMessages.AnyAsync(entry => entry.Id == message.MessageId, cancellationToken)) return;

        // Claim the pending order atomically. A duplicate waits for the first transaction and then matches no row.
        var claimed = await db.Orders.Where(order => order.Id == message.OrderId &&
                order.AccountId == message.AccountId && order.Status == OrderStatus.Pending)
            .ExecuteUpdateAsync(setters => setters.SetProperty(order => order.Status, OrderStatus.Executed),
                cancellationToken);
        if (claimed == 0) return;

        var order = await db.Orders.AsNoTracking().SingleAsync(entry => entry.Id == message.OrderId, cancellationToken);

        // Keep the account row locked while reading and updating the position.
        var account = await db.Accounts.Where(entry => entry.Id == order.AccountId && entry.UsdReserved >= order.ReservedUsd)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(entry => entry.UsdReserved, entry => entry.UsdReserved - order.ReservedUsd), cancellationToken);
        if (account != 1) throw new InvalidOperationException("Reserva da ordem não encontrada.");

        var position = await db.Positions.AsNoTracking()
            .SingleOrDefaultAsync(entry => entry.AccountId == order.AccountId && entry.Symbol == order.Symbol,
                cancellationToken);

        var quantity = (position?.Quantity ?? 0m) + order.Quantity;
        var status = quantity > BuyOrders.MaxPositionQuantity ? OrderStatus.Rejected : OrderStatus.Executed;
        if (status == OrderStatus.Rejected)
        {
            await db.Orders.Where(entry => entry.Id == order.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(entry => entry.Status, OrderStatus.Rejected), cancellationToken);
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
        var update = new OrderStatusChanged(Guid.NewGuid(), order.Id, order.AccountId, status, now,
            status == OrderStatus.Rejected ? "Limite da posição atingido." : null);
        db.ProcessedMessages.Add(new ProcessedMessage(message.MessageId, order.Id, now.UtcDateTime));
        db.OutboxMessages.Add(new OutboxMessage(update.MessageId, order.Id, OrderMessaging.StatusKey,
            JsonSerializer.Serialize(update, OrderMessaging.Json), now.UtcDateTime, null));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
