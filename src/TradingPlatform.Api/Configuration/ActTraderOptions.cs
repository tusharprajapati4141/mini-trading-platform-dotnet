namespace TradingPlatform.Api.Configuration;

/// <summary>
/// Configuration settings for ActTrader REST authentication, WebSocket streaming,
/// and optional simulated demo feed fallback for local evaluation.
/// Sensitive values (Username, Password) must be supplied via environment variables,
/// user secrets, or runtime connection API — never hardcoded in source control.
/// </summary>
public sealed class ActTraderOptions
{
    public const string SectionName = "ActTrader";

    public string AuthEndpoint { get; set; } = "http://s138.acttrader.com:11138/api/v2/auth/token";
    public string WebSocketEndpoint { get; set; } = "ws://s138.acttrader.com:23138/ws?token={TOKEN}";
    public string InstrumentsEndpoint { get; set; } = "http://s138.acttrader.com:11138/api/v2/market/instruments";

    public string? Username { get; set; }
    public string? Password { get; set; }

    /// <summary>
    /// When true, runs the built-in simulated market feed instead of connecting to ActTrader.
    /// Automatically set to false when ACTTRADER_USERNAME/PASSWORD are provided unless explicitly forced.
    /// </summary>
    public bool UseMockFeed { get; set; } = true;

    /// <summary>
    /// When true and live ActTrader auth fails (401/network) or the demo WS streams only
    /// placeholder bid=0/ask=0 quotes, supplements/falls back to simulated ticks so the UI stays usable.
    /// </summary>
    public bool AutoFallbackToMockOnAuthError { get; set; } = true;

    public int TokenLifetimeMinutes { get; set; } = 60;
    public int UiThrottleIntervalMs { get; set; } = 150;
    public int MockTickIntervalMs { get; set; } = 650;
    public int ReconnectBaseDelayMs { get; set; } = 2000;
    public int ReconnectMaxDelayMs { get; set; } = 30000;

    public List<string> DefaultInstruments { get; set; } = new()
    {
        "EURUSD",
        "GBPUSD",
        "USDJPY",
        "BTCUSD",
        "UKOIL",
        "USDCHF"
    };
}
