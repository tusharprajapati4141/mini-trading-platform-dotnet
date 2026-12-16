namespace TradingPlatform.Api.Models;

public sealed class PositionSummary
{
    public string Symbol { get; set; } = string.Empty;
    public decimal NetPosition { get; set; }
    public string Side { get; set; } = "Flat"; // Long | Short | Flat
    public decimal AvgEntryPrice { get; set; }
    public decimal CurrentPrice { get; set; }
    public decimal UnrealizedPnl { get; set; }
    public decimal UnrealizedPnlPercent { get; set; }
    public int TradeCount { get; set; }
}

public enum FeedConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Error
}

public sealed class ConnectionStatusInfo
{
    public string State { get; set; } = nameof(FeedConnectionState.Disconnected);
    public string FeedMode { get; set; } = "Simulated"; // Live | Simulated | SimulatedFallback
    public string Message { get; set; } = "Not connected";
    public bool IsAuthenticated { get; set; }
    public bool HasCredentials { get; set; }
    public DateTime? TokenExpiresAt { get; set; }
    public IReadOnlyList<string> SubscribedSymbols { get; set; } = Array.Empty<string>();
    public DateTime? LastMessageAt { get; set; }
    public int ReconnectAttempts { get; set; }
    public DateTime ServerTime { get; set; } = DateTime.UtcNow;
}
