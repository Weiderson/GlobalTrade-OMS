using GlobalTrade.Application;
using Xunit;

namespace GlobalTrade.UnitTests;

public sealed class BuyOrdersTests
{
    [Fact]
    public void SupportsFractionalLotsAndRoundsReservationToCents()
    {
        Assert.True(BuyOrders.IsValidQuantity(0.250001m));
        Assert.False(BuyOrders.IsValidQuantity(0.2500001m));
        Assert.False(BuyOrders.IsValidQuantity(0m));
        Assert.Equal(0.01m, BuyOrders.CalculateReservation(0.000025m, 200m));
    }

    [Fact]
    public void OnlyAllowsListedSymbols()
    {
        Assert.True(BuyOrders.IsSupportedSymbol("AAPL"));
        Assert.False(BuyOrders.IsSupportedSymbol("ZZZZ"));
    }
}
