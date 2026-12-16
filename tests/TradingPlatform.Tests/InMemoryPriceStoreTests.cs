using TradingPlatform.Api.Services;

namespace TradingPlatform.Tests;

public sealed class InMemoryPriceStoreTests
{
    [Fact]
    public void UpsertTick_TracksDirectionHighLowAndDirtyBatch()
    {
        var store = new InMemoryPriceStore();

        var first = store.UpsertTick("eurusd", 1.0830m, 1.0832m, "t1");
        Assert.NotNull(first);
        Assert.Equal("EURUSD", first!.Symbol);
        Assert.Equal("flat", first.Direction);
        Assert.Equal(1.0831m, first.LastPrice);

        var second = store.UpsertTick("EURUSD", 1.0840m, 1.0842m, "t2");
        Assert.NotNull(second);
        Assert.Equal("up", second!.Direction);
        Assert.Equal(1.0841m, second.High);
        Assert.Equal(1.0831m, second.Low);

        var batch = store.DrainDirtyTicks();
        Assert.Single(batch);
        Assert.Equal(1.0841m, batch[0].LastPrice);

        // Draining again with no new ticks returns empty
        Assert.Empty(store.DrainDirtyTicks());
    }

    [Fact]
    public void UpsertTick_InvalidNegativeOrZeroPrices_Ignored()
    {
        var store = new InMemoryPriceStore();
        Assert.Null(store.UpsertTick("EURUSD", 0m, 0m, "t1"));
        Assert.Empty(store.GetAllPrices());
    }
}
