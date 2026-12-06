namespace GlobalTrade.Domain;

public interface IAccountRepository
{
    Task<Account?> FindAsync(Guid accountId, CancellationToken cancellationToken);
}

public interface IPositionRepository
{
    Task<IReadOnlyList<Position>> ListAsync(Guid accountId, CancellationToken cancellationToken);
}

public interface IOrderRepository
{
    Task<IReadOnlyList<Order>> ListAsync(Guid accountId, CancellationToken cancellationToken);
    Task<Order?> FindAsync(Guid accountId, Guid orderId, CancellationToken cancellationToken);
}

public interface IOrderAuditRepository
{
    Task<IReadOnlyList<OrderAuditLog>> ListAsync(Guid orderId, CancellationToken cancellationToken);
}
