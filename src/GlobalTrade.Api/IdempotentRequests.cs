using System.Data;
using System.Text.Json;
using GlobalTrade.Domain;
using GlobalTrade.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GlobalTrade.Api;

internal sealed class IdempotentRequests(GlobalTradeDbContext db)
{
    public async Task<IResult> ExecuteAsync<T>(HttpRequest request, string operation, string fingerprint,
        Func<Task<IResult>> execute, Func<T, IResult> replay, CancellationToken cancellationToken)
    {
        if (!request.Headers.TryGetValue("Idempotency-Key", out var values)) return await execute();
        if (values.Count != 1 || !Guid.TryParseExact(values[0], "D", out var key) || key == Guid.Empty)
        {
            return Results.Problem(title: "Informe uma chave de idempotência no formato UUID.", statusCode: 400);
        }

        var accountId = DemoAccount.Id;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        // O índice único serializa requisições concorrentes que usam a mesma chave.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO RequestReceipts (AccountId, Operation, RequestKey, Fingerprint)
            VALUES ({accountId.ToString()}, {operation}, {key.ToString()}, {fingerprint})
            ON DUPLICATE KEY UPDATE RequestKey = RequestKey
            """, cancellationToken);
        var receipt = await db.RequestReceipts.SingleAsync(
            entry => entry.AccountId == accountId && entry.Operation == operation && entry.RequestKey == key,
            cancellationToken);

        if (receipt.Fingerprint != fingerprint)
        {
            return Results.Problem(title: "A chave de idempotência já foi usada com outros dados.", statusCode: 409);
        }

        if (receipt.ResponseJson is { } json)
        {
            return replay(JsonSerializer.Deserialize<T>(json, OrderMessaging.Json)!);
        }

        var result = await execute();
        if (result is IValueHttpResult { Value: T response })
        {
            receipt.ResponseJson = JsonSerializer.Serialize(response, OrderMessaging.Json);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return result;
    }
}
