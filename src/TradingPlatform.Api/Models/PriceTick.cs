namespace TradingPlatform.Api.Models;

/// <summary>
/// Latest in-memory market snapshot for a subscribed instrument.
/// </summary>
public sealed class PriceTick
{
    public string Symbol { get; set; } = string.Empty;
    public decimal Bid { get; set; }
    public decimal Ask { get; set; }
    public decimal LastPrice { get; set; }
    public decimal Spread { get; set; }
    public decimal OpenPrice { get; set; }
    public decimal High { get; set; }
    public decimal Low { get; set; }
    public decimal Change { get; set; }
    public decimal ChangePercent { get; set; }
    public string Direction { get; set; } = "flat"; // up | down | flat
    public DateTime Timestamp { get; set; }
    public string? SourceTime { get; set; }
}
