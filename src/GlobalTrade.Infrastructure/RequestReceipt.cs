namespace GlobalTrade.Infrastructure;

public sealed class RequestReceipt
{
    public Guid AccountId { get; init; }
    public string Operation { get; init; } = "";
    public Guid RequestKey { get; init; }
    public string Fingerprint { get; init; } = "";
    public string? ResponseJson { get; set; }
}
