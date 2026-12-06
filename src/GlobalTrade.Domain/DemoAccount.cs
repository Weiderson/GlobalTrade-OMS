namespace GlobalTrade.Domain;

public static class DemoAccount
{
    public static Guid Id { get; } = Guid.Parse("00000000-0000-0000-0000-000000000001");
    public const decimal MaxBalance = 9_999_999_999_999_999.99m;
}
