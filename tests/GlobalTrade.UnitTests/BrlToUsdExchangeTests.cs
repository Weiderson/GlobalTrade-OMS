using GlobalTrade.Application;
using Xunit;

namespace GlobalTrade.UnitTests;

public sealed class BrlToUsdExchangeTests
{
    [Fact]
    public void CalculateAppliesSpreadToGrossUsdAmount()
    {
        var result = BrlToUsdExchange.Calculate(1000m, 0.20m);

        Assert.Equal(new ExchangeResponse(1000m, 0.20m, 0.005m, 199m), result);
    }

    [Fact]
    public void CalculateRoundsOnlyFinalUsdAmount()
    {
        var result = BrlToUsdExchange.Calculate(1m, 1m);

        Assert.Equal(1m, result.AmountUsd);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CalculateRejectsNonPositiveBrlAmount(int amountBrl)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(
            () => BrlToUsdExchange.Calculate(amountBrl, 0.20m));

        Assert.Equal("amountBrl", error.ParamName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CalculateRejectsNonPositiveExchangeRate(int usdPerBrl)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(
            () => BrlToUsdExchange.Calculate(1000m, usdPerBrl));

        Assert.Equal("usdPerBrl", error.ParamName);
    }
}
