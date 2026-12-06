using GlobalTrade.Application;
using Xunit;

namespace GlobalTrade.UnitTests;

public sealed class DemoExchangeTests
{
    [Fact]
    public void QuoteUsesTheSimulatedRate()
    {
        Assert.Equal(new ExchangeResponse(100m, 0.20m, 0.005m, 19.90m), DemoExchange.Quote(100m));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.001")]
    [InlineData("0.01")]
    [InlineData("10000000000000000")]
    public void QuoteRejectsAmountsOutsideTheSupportedPrecisionAndRange(string amount)
    {
        Assert.Null(DemoExchange.Quote(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)));
    }
}
