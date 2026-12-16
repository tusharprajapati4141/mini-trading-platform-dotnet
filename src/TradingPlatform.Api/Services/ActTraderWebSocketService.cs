using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using TradingPlatform.Api.Configuration;
using TradingPlatform.Api.Hubs;
using TradingPlatform.Api.Models;

namespace TradingPlatform.Api.Services;

public interface IActTraderWebSocketService
{
    ConnectionStatusInfo GetStatus();
    Task SubscribeAsync(IEnumerable<string> symbols, CancellationToken cancellationToken = default);
    Task UnsubscribeAsync(IEnumerable<string> symbols, CancellationToken cancellationToken = default);
    Task TriggerReconnectAsync();
    Task SetFeedModeAsync(bool useMockFeed);
}

/// <summary>
/// Manages the ActTrader WebSocket connection (with HTTP Digest auth, subscription lifecycle,
/// exponential backoff reconnects, and optional simulated feed mode + zero-tick/auth fallback),
/// plus throttled SignalR price broadcasting.
/// </summary>
public sealed class ActTraderWebSocketService : BackgroundService, IActTraderWebSocketService
{
    private static readonly Dictionary<string, decimal> SimulatedBasePrices = new(StringComparer.OrdinalIgnoreCase)
    {
        ["EURUSD"] = 1.08345m,
        ["GBPUSD"] = 1.27210m,
        ["USDJPY"] = 156.245m,
        ["BTCUSD"] = 67654.10m,
        ["BTC-USD"] = 67654.10m,
        ["UKOIL"] = 77.35m,
        ["USOIL"] = 77.35m,
        ["USDCHF"] = 0.89240m,
        ["XAUUSD"] = 2334.40m,
        ["ETH-USD"] = 3420.50m,
        ["AUDUSD"] = 0.66420m
    };

    private readonly IActTraderAuthService _authService;
    private readonly IPriceStore _priceStore;
    private readonly IHubContext<TradingHub> _hubContext;
    private readonly IOptions<ActTraderOptions> _options;
    private readonly ILogger<ActTraderWebSocketService> _logger;

    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly SemaphoreSlim _wakeSignal = new(0, int.MaxValue);
    private readonly object _stateLock = new();
    private readonly HashSet<string> _subscribedSymbols;

    private ClientWebSocket? _activeSocket;
    private CancellationTokenSource? _sessionCts;

    private FeedConnectionState _state = FeedConnectionState.Disconnected;
    private string _feedMode;
    private bool _useMockFeed;
    private string _statusMessage = "Initializing...";
    private DateTime? _lastMessageAt;
    private int _reconnectAttempts;
    private bool _liveZeroFallbackActive;

    public ActTraderWebSocketService(
        IActTraderAuthService authService,
        IPriceStore priceStore,
        IHubContext<TradingHub> hubContext,
        IOptions<ActTraderOptions> options,
        ILogger<ActTraderWebSocketService> logger)
    {
        _authService = authService;
        _priceStore = priceStore;
        _hubContext = hubContext;
        _options = options;
        _logger = logger;

        _useMockFeed = options.Value.UseMockFeed;
        _feedMode = _useMockFeed ? "Simulated" : "Live";

        _subscribedSymbols = new HashSet<string>(
            options.Value.DefaultInstruments
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim().ToUpperInvariant()),
            StringComparer.OrdinalIgnoreCase);
    }

    public ConnectionStatusInfo GetStatus()
    {
        lock (_stateLock)
        {
            return new ConnectionStatusInfo
            {
                State = _state.ToString(),
                FeedMode = _feedMode,
                Message = _statusMessage,
                IsAuthenticated = _authService.IsAuthenticated,
                HasCredentials = _authService.HasCredentials,
                TokenExpiresAt = _authService.TokenExpiresAt,
                SubscribedSymbols = _subscribedSymbols.OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToList(),
                LastMessageAt = _lastMessageAt,
                ReconnectAttempts = _reconnectAttempts,
                ServerTime = DateTime.UtcNow
            };
        }
    }

    public async Task SubscribeAsync(IEnumerable<string> symbols, CancellationToken cancellationToken = default)
    {
        var normalized = symbols
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim().ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (normalized.Count == 0)
            return;

        lock (_stateLock)
        {
            foreach (var sym in normalized)
                _subscribedSymbols.Add(sym);
        }

        if (!_useMockFeed)
        {
            await SendSubscriptionCommandAsync("subscribe", normalized, cancellationToken);
        }

        await BroadcastStatusAsync();
    }

    public async Task UnsubscribeAsync(IEnumerable<string> symbols, CancellationToken cancellationToken = default)
    {
        var normalized = symbols
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim().ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (normalized.Count == 0)
            return;

        lock (_stateLock)
        {
            foreach (var sym in normalized)
                _subscribedSymbols.Remove(sym);
        }

        if (!_useMockFeed)
        {
            await SendSubscriptionCommandAsync("unsubscribe", normalized, cancellationToken);
        }

        await BroadcastStatusAsync();
    }

    public Task TriggerReconnectAsync()
    {
        _logger.LogInformation("Manual feed reconnect triggered (useMockFeed={UseMockFeed}).", _useMockFeed);
        _authService.InvalidateToken();

        lock (_stateLock)
        {
            _reconnectAttempts = 0;
            _liveZeroFallbackActive = false;
        }

        CancelCurrentSession();
        return Task.CompletedTask;
    }

    public Task SetFeedModeAsync(bool useMockFeed)
    {
        lock (_stateLock)
        {
            _useMockFeed = useMockFeed;
            _feedMode = useMockFeed ? "Simulated" : "Live";
            _reconnectAttempts = 0;
            _liveZeroFallbackActive = false;
        }

        if (!useMockFeed)
            _authService.InvalidateToken();

        _logger.LogInformation("Feed mode switched to {Mode}.", useMockFeed ? "Simulated" : "Live");
        CancelCurrentSession();
        return Task.CompletedTask;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var throttleTask = RunUiThrottleLoopAsync(stoppingToken);
        var connectionTask = RunFeedSupervisorAsync(stoppingToken);

        await Task.WhenAll(throttleTask, connectionTask);
    }

    private async Task RunUiThrottleLoopAsync(CancellationToken stoppingToken)
    {
        var intervalMs = Math.Clamp(_options.Value.UiThrottleIntervalMs, 50, 2000);
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(intervalMs));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                var batch = _priceStore.DrainDirtyTicks();
                if (batch.Count > 0)
                {
                    await _hubContext.Clients.All.SendAsync("ReceivePrices", batch, stoppingToken);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on shutdown
        }
    }

    private async Task RunFeedSupervisorAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            bool mockMode;
            lock (_stateLock)
            {
                mockMode = _useMockFeed;
            }

            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            _sessionCts = linkedCts;

            try
            {
                if (mockMode)
                {
                    await RunSimulatedFeedAsync(linkedCts.Token);
                }
                else
                {
                    await RunLiveActTraderFeedAsync(linkedCts.Token, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (OperationCanceledException)
            {
                continue;
            }
            finally
            {
                _sessionCts = null;
            }
        }
    }

    private async Task RunSimulatedFeedAsync(CancellationToken ct)
    {
        string modeLabel;
        List<string> symbols;
        lock (_stateLock)
        {
            if (_feedMode != "SimulatedFallback")
                _feedMode = "Simulated";
            modeLabel = _feedMode == "SimulatedFallback"
                ? "Simulated Demo Feed (ActTrader fallback active)"
                : "Simulated Demo Feed";
            symbols = _subscribedSymbols.ToList();
        }

        await UpdateStateAsync(
            FeedConnectionState.Connected,
            $"Streaming {modeLabel} ({symbols.Count} instruments)");

        _logger.LogInformation("Started {ModeLabel} for instruments: {Symbols}",
            modeLabel, string.Join(", ", symbols));

        var tickInterval = Math.Clamp(_options.Value.MockTickIntervalMs, 150, 5000);
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(tickInterval));

        EmitSimulatedBatch();

        while (await timer.WaitForNextTickAsync(ct))
        {
            EmitSimulatedBatch();
        }
    }

    private async Task RunZeroTickSupplementLoopAsync(CancellationToken ct)
    {
        var tickInterval = Math.Clamp(_options.Value.MockTickIntervalMs, 150, 5000);
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(tickInterval));

        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                bool active;
                lock (_stateLock)
                {
                    active = _liveZeroFallbackActive;
                }

                if (active)
                {
                    EmitSimulatedBatch();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when WS session closes
        }
    }

    private void EmitSimulatedBatch()
    {
        List<string> symbols;
        lock (_stateLock)
        {
            symbols = _subscribedSymbols.ToList();
        }

        var now = DateTime.UtcNow;
        var iso = now.ToString("O");

        foreach (var symbol in symbols)
        {
            var basePrice = SimulatedBasePrices.TryGetValue(symbol, out var known)
                ? known
                : 100.00m;

            var currentMid = _priceStore.TryGetLatestPrice(symbol, out var existing)
                ? existing.LastPrice
                : basePrice;

            var pctMove = (decimal)(Random.Shared.NextDouble() - 0.5) * 0.002m;
            var nextMid = Math.Max(0.0001m, currentMid * (1m + pctMove));
            var halfSpread = nextMid * 0.00025m;

            var decimals = symbol.Contains("JPY") ? 3 : nextMid >= 1000m ? 2 : 5;
            var bid = Math.Round(nextMid - halfSpread, decimals);
            var ask = Math.Round(nextMid + halfSpread, decimals);

            _priceStore.UpsertTick(symbol, bid, ask, iso, now);
        }

        lock (_stateLock)
        {
            _lastMessageAt = now;
        }
    }

    private async Task RunLiveActTraderFeedAsync(CancellationToken sessionCt, CancellationToken appStoppingCt)
    {
        var baseDelay = Math.Max(500, _options.Value.ReconnectBaseDelayMs);
        var maxDelay = Math.Max(baseDelay, _options.Value.ReconnectMaxDelayMs);

        while (!sessionCt.IsCancellationRequested)
        {
            if (!_authService.HasCredentials)
            {
                if (_options.Value.AutoFallbackToMockOnAuthError)
                {
                    _logger.LogInformation("No ActTrader credentials configured; activating Simulated Demo Feed.");
                    lock (_stateLock)
                    {
                        _useMockFeed = true;
                        _feedMode = "Simulated";
                    }
                    return;
                }

                await UpdateStateAsync(
                    FeedConnectionState.Disconnected,
                    "ActTrader credentials not configured. Set ACTTRADER_USERNAME & ACTTRADER_PASSWORD or use API Setup.");

                await _wakeSignal.WaitAsync(TimeSpan.FromSeconds(30), sessionCt);
                continue;
            }

            try
            {
                await UpdateStateAsync(FeedConnectionState.Connecting, "Authenticating with ActTrader REST API...");
                var token = await _authService.GetTokenAsync(forceRefresh: false, sessionCt);

                var wsUrl = _options.Value.WebSocketEndpoint.Replace("{TOKEN}", Uri.EscapeDataString(token));
                await UpdateStateAsync(FeedConnectionState.Connecting, "Connecting to ActTrader live price feed...");

                using var ws = new ClientWebSocket();
                ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
                _activeSocket = ws;

                await ws.ConnectAsync(new Uri(wsUrl), sessionCt);

                lock (_stateLock)
                {
                    _reconnectAttempts = 0;
                    _feedMode = "Live";
                    _liveZeroFallbackActive = false;
                }

                List<string> symbolsSnapshot;
                lock (_stateLock)
                {
                    symbolsSnapshot = _subscribedSymbols.ToList();
                }

                await SendSubscriptionCommandAsync("subscribe", symbolsSnapshot, sessionCt);
                await UpdateStateAsync(
                    FeedConnectionState.Connected,
                    $"Connected to ActTrader WebSocket ({symbolsSnapshot.Count} instruments)");

                _logger.LogInformation("Connected to ActTrader WebSocket ({WsEndpoint}) and subscribed to {Count} instruments.",
                    _options.Value.WebSocketEndpoint, symbolsSnapshot.Count);

                using var supplementCts = CancellationTokenSource.CreateLinkedTokenSource(sessionCt);
                var supplementTask = RunZeroTickSupplementLoopAsync(supplementCts.Token);

                try
                {
                    await ReceiveLoopAsync(ws, sessionCt);
                }
                finally
                {
                    supplementCts.Cancel();
                    try { await supplementTask; } catch { /* ignore cancellation */ }
                }

                if (!sessionCt.IsCancellationRequested)
                {
                    await UpdateStateAsync(FeedConnectionState.Disconnected, "WebSocket closed by remote server. Reconnecting...");
                }
            }
            catch (OperationCanceledException) when (sessionCt.IsCancellationRequested || appStoppingCt.IsCancellationRequested)
            {
                throw;
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized && _options.Value.AutoFallbackToMockOnAuthError)
            {
                _logger.LogWarning(
                    "Live ActTrader returned 401 Unauthorized ({Message}). Falling back to Simulated Demo Feed.",
                    ex.Message);
                _authService.InvalidateToken();
                lock (_stateLock)
                {
                    _useMockFeed = true;
                    _feedMode = "SimulatedFallback";
                    _reconnectAttempts = 0;
                }
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "ActTrader WebSocket/Auth error: {Message}", ex.Message);
                _authService.InvalidateToken();
                await UpdateStateAsync(FeedConnectionState.Error, ex.Message);
            }
            finally
            {
                _activeSocket = null;
            }

            if (sessionCt.IsCancellationRequested)
                break;

            int attempt;
            lock (_stateLock)
            {
                _reconnectAttempts++;
                attempt = _reconnectAttempts;
            }

            var exponent = Math.Min(attempt - 1, 6);
            var delayMs = Math.Min(maxDelay, baseDelay * (1 << exponent));
            var jitterMs = Random.Shared.Next(0, 500);
            var totalDelay = TimeSpan.FromMilliseconds(delayMs + jitterMs);

            _logger.LogInformation("Scheduling WebSocket reconnect attempt #{Attempt} in {DelayMs}ms.", attempt, totalDelay.TotalMilliseconds);
            await _wakeSignal.WaitAsync(totalDelay, sessionCt);
        }
    }

    private async Task ReceiveLoopAsync(ClientWebSocket ws, CancellationToken ct)
    {
        var buffer = new byte[8192];
        using var messageStream = new MemoryStream();
        var consecutiveZeroTicks = 0;

        while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            messageStream.SetLength(0);
            WebSocketReceiveResult result;

            do
            {
                result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    _logger.LogWarning("ActTrader WebSocket close frame received: {Status} - {Description}",
                        result.CloseStatus, result.CloseStatusDescription);
                    return;
                }

                if (result.Count > 0)
                    messageStream.Write(buffer, 0, result.Count);
            }
            while (!result.EndOfMessage);

            if (result.MessageType != WebSocketMessageType.Text || messageStream.Length == 0)
                continue;

            var rawText = Encoding.UTF8.GetString(messageStream.GetBuffer(), 0, (int)messageStream.Length);
            var parsed = ActTraderTickerParser.ParseDetailed(rawText, _logger);

            if (parsed.Ticks.Count > 0)
            {
                consecutiveZeroTicks = 0;
                var wasFallback = false;
                lock (_stateLock)
                {
                    if (_liveZeroFallbackActive)
                    {
                        _liveZeroFallbackActive = false;
                        _feedMode = "Live";
                        wasFallback = true;
                    }
                    _lastMessageAt = DateTime.UtcNow;
                }

                if (wasFallback)
                {
                    await UpdateStateAsync(FeedConnectionState.Connected, "Streaming live ActTrader quotes");
                }

                var now = DateTime.UtcNow;
                foreach (var item in parsed.Ticks)
                {
                    _priceStore.UpsertTick(item.Symbol, item.Bid, item.Ask, item.SourceTime, now);
                }
            }
            else if (parsed.ZeroPlaceholderCount > 0)
            {
                consecutiveZeroTicks += parsed.ZeroPlaceholderCount;
                if (consecutiveZeroTicks >= 3 &&
                    _options.Value.AutoFallbackToMockOnAuthError)
                {
                    bool activateFallback = false;
                    lock (_stateLock)
                    {
                        if (!_liveZeroFallbackActive)
                        {
                            _liveZeroFallbackActive = true;
                            _feedMode = "SimulatedFallback";
                            activateFallback = true;
                        }
                    }

                    if (activateFallback)
                    {
                        _logger.LogWarning(
                            "ActTrader Demo WebSocket is connected and authenticated, but streaming bid=0/ask=0 placeholder ticks. Activating simulated fallback quotes while keeping live WS open.");
                        EmitSimulatedBatch();
                        await UpdateStateAsync(
                            FeedConnectionState.Connected,
                            "Live ActTrader WS connected (demo feed sent bid=0/ask=0 placeholders; simulated quotes active)");
                    }
                }
            }
        }
    }

    private async Task SendSubscriptionCommandAsync(string method, IReadOnlyList<string> symbols, CancellationToken ct)
    {
        if (symbols.Count == 0)
            return;

        var socket = _activeSocket;
        if (socket is null || socket.State != WebSocketState.Open)
            return;

        var payload = JsonSerializer.Serialize(new { m = method, p = symbols });
        var bytes = Encoding.UTF8.GetBytes(payload);

        await _sendLock.WaitAsync(ct);
        try
        {
            if (socket.State == WebSocketState.Open)
            {
                await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct);
                _logger.LogInformation("Sent WebSocket {Method} for {Symbols}.", method, string.Join(", ", symbols));
            }
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private void CancelCurrentSession()
    {
        try
        {
            _sessionCts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Ignore race if supervisor already disposed CTS
        }

        if (_wakeSignal.CurrentCount == 0)
            _wakeSignal.Release();
    }

    private async Task UpdateStateAsync(FeedConnectionState newState, string message)
    {
        lock (_stateLock)
        {
            _state = newState;
            _statusMessage = message;
        }

        await BroadcastStatusAsync();
    }

    private async Task BroadcastStatusAsync()
    {
        try
        {
            await _hubContext.Clients.All.SendAsync("ReceiveConnectionStatus", GetStatus());
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to broadcast connection status to SignalR clients.");
        }
    }
}
