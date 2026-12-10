using System.Text.Json;
using GlobalTrade.Application;
using GlobalTrade.Domain;
using Microsoft.EntityFrameworkCore;

namespace GlobalTrade.Infrastructure;

public sealed class MySqlOrders(GlobalTradeDbContext db) : IBuyOrderStore, IOrderRepository
{
    public async Task<IReadOnlyList<Order>> ListAsync(Guid accountId, CancellationToken cancellationToken) =>
        await db.Orders.AsNoTracking().Where(order => order.AccountId == accountId)
            .OrderByDescending(order => order.CreatedAt).ThenBy(order => order.Id).ToListAsync(cancellationToken);

    public Task<Order?> FindAsync(Guid accountId, Guid orderId, CancellationToken cancellationToken) =>
        db.Orders.AsNoTracking().SingleOrDefaultAsync(
            order => order.AccountId == accountId && order.Id == orderId, cancellationToken);

    public async Task<bool> TryCreateAsync(Order order, string? origin, CancellationToken cancellationToken)
    {
        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        var reserved = await db.Accounts.Where(account => account.Id == order.AccountId &&
                account.UsdAvailable >= order.ReservedUsd &&
                account.UsdReserved <= DemoAccount.MaxBalance - order.ReservedUsd)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(account => account.UsdAvailable, account => account.UsdAvailable - order.ReservedUsd)
                .SetProperty(account => account.UsdReserved, account => account.UsdReserved + order.ReservedUsd),
                cancellationToken);

        if (reserved == 0) return false;

        var message = new OrderCreated(Guid.NewGuid(), order.Id, order.AccountId, order.Symbol,
            order.Quantity, order.UnitPriceUsd, order.ReservedUsd, order.CreatedAt, origin);
        db.Orders.Add(order);
        db.OutboxMessages.Add(new OutboxMessage(message.MessageId, order.Id, OrderMessaging.CreatedKey,
            JsonSerializer.Serialize(message, OrderMessaging.Json), order.CreatedAt.UtcDateTime, null));
        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
