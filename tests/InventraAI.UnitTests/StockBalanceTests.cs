using InventraAI.Domain;

namespace InventraAI.UnitTests;

public sealed class StockBalanceTests
{
    [Fact]
    public void RejectsNegativeStockWithoutChangingBalanceOrVersion()
    {
        var balance = new StockBalance();
        balance.Apply(5);
        var version = balance.Version;
        Assert.Throws<InventoryRuleException>(() => balance.Apply(-6));
        Assert.Equal(5, balance.Quantity);
        Assert.Equal(version, balance.Version);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RejectsZeroAndOverflowAtMaximum(int delta)
    {
        var balance = new StockBalance();
        Assert.Equal(0, balance.Apply(int.MaxValue));
        Assert.Throws<InventoryRuleException>(() => balance.Apply(delta));
        Assert.Equal(int.MaxValue, balance.Quantity);
    }
}
