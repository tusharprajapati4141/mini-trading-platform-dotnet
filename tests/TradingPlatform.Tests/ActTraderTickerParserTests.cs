using TradingPlatform.Api.Services;

namespace TradingPlatform.Tests;

public sealed class ActTraderTickerParserTests
{
    [Fact]
    public void Parse_DocumentedTickerPayload_ExtractsSymbolBidAskAndTime()
    {
        var json = """
        {
          "event": "ticker",
          "payload": [
            {
              "m": "BTC-USD",
              "time": "2020-08-06T12:03:24.838711472",
              "bid": 9375.196,
              "ask": 9379.384
            },
            {
              "m": "GBPUSD",
              "time": "2020-08-06T12:03:25.000",
              "bid": 1.27210,
              "ask": 1.27218
            }
          ]
        }
        """;

        var ticks = ActTraderTickerParser.Parse(json);

        Assert.Equal(2, ticks.Count);
        Assert.Equal("BTC-USD", ticks[0].Symbol);
        Assert.Equal(9375.196m, ticks[0].Bid);
        Assert.Equal(9379.384m, ticks[0].Ask);
        Assert.Equal("GBPUSD", ticks[1].Symbol);
    }

    [Fact]
    public void Parse_NonTickerEvent_ReturnsEmpty()
    {
        var json = """{"event":"subscribed","payload":["BTC-USD"]}""";
        var ticks = ActTraderTickerParser.Parse(json);
        Assert.Empty(ticks);
    }

    [Fact]
    public void Parse_MalformedJson_DoesNotThrowAndReturnsEmpty()
    {
        var ticks = ActTraderTickerParser.Parse("{not-valid-json");
        Assert.Empty(ticks);
    }

    [Fact]
    public void Parse_BareArrayAndPlaceholderZeroTicks_FiltersZeroAndParsesValid()
    {
        var json = """
        [
          { "s": "EURUSD", "bid": 0, "ask": 0, "time": "2020-01-01T00:00:00" },
          { "s": "USOIL", "bid": 77.30, "ask": 77.40, "time": "2026-01-01T00:00:00" }
        ]
        """;

        var ticks = ActTraderTickerParser.Parse(json);

        Assert.Single(ticks);
        Assert.Equal("USOIL", ticks[0].Symbol);
        Assert.Equal(77.30m, ticks[0].Bid);
        Assert.Equal(77.40m, ticks[0].Ask);
    }

    [Fact]
    public void Parse_HeartbeatString_ReturnsEmpty()
    {
        Assert.Empty(ActTraderTickerParser.Parse("heartbeat"));
    }
}
