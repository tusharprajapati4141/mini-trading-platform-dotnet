namespace TradingPlatform.Api.Configuration;

/// <summary>
/// Configuration settings for ActTrader REST authentication, WebSocket streaming,
/// and optional simulated demo feed mode for local evaluation.
/// Sensitive values (Username, Password) must be supplied via environment variables,
/// user secrets, or runtime connection API — never hardcoded in source control.
/// </summary>
public sealed class ActTraderOptions
{
    public const string SectionName = "ActTrader";

    public string AuthEndpoint { get; set; } = "http://s138.acttrader.com:10138/api/v2/auth/token";
    public string WebSocketEndpoint { get; set; } = "ws://s138.acttrader.com:22138/ws?token={TOKEN}";
    public string InstrumentsEndpoint { get; set; } = "http://s138.acttrader.com:10138/api/v2/market/instruments";

    public string? Username { get; set; }
    public string? Password { get; set; }

    /// <summary>
    /// When true, runs the built-in simulated market feed instead of connecting to ActTrader.
    /// Useful for zero-credential local demos or when a demo account lacks API entitlement.
    /// </summary>
    public bool UseMockFeed { get; set; } = true;

    /// <summary>
    /// When true and live ActTrader auth returns 401/access_denied, automatically falls back
    /// to the simulated feed so the trading terminal remains usable without manual intervention.
    /// </summary>
    public bool AutoFallbackToMockOnAuthError { get; set; } = true;

    public int TokenLifetimeMinutes { get; set; } = 60;
    public int UiThrottleIntervalMs { get; set; } = 150;
    public int MockTickIntervalMs { get; set; } = 650;
    public int ReconnectBaseDelayMs { get; set; } = 2000;
    public int ReconnectMaxDelayMs { get; set; } = 30000;

    public List<string> DefaultInstruments { get; set; } = new()
    {
        "BTC-USD",
        "GBPUSD",
        "USDJPY",
        "EURUSD",
        "XAUUSD",
        "USOIL"
    };
}
