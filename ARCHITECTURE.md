# Architecture Overview

## System Components

```
+-----------------------+        SignalR (/hubs/trading)         +-----------------------------+
|  React + TS Frontend  | <====================================> |  ASP.NET Core 8.0 Web API   |
|  (Live Dashboard,     |        REST (/api/prices, /orders,     |  - Controllers + Swagger    |
|   Order Panel,        |         /trades, /positions, /health)  |  - TradingHub (SignalR)     |
|   Trade History, PnL) | <------------------------------------> |  - TradingService           |
+-----------------------+                                        +--------------+--------------+
                                                                                |
                         +------------------------------------------------------+----------------------------------+
                         |                                                      |                                  |
                         v                                                      v                                  v
          +--------------+--------------+                        +--------------+--------------+    +--------------+--------------+
          |   ActTraderAuthService      |                        | ActTraderWebSocketService   |    |    TradeRepository +        |
          |  - HTTP Digest (RFC 2617/   |                        |  - BackgroundService        |    |    TradingDbContext         |
          |    7616) + Basic fallback   |                        |  - Subscribe/Unsubscribe    |    |  - SQLite persistence       |
          |  - Token cache & refresh    |                        |  - Exponential backoff      |    |  - Sequential TRD IDs       |
          +--------------+--------------+                        |  - 150ms UI throttle timer  |    +-----------------------------+
                         |                                       +--------------+--------------+
                         v                                                      |
          http://s138.acttrader.com:10138/api/v2/auth/token                     v
                                                                 ws://s138.acttrader.com:22138/ws?token={TOKEN}
```

## Key Design Decisions

1. **In-Memory Latest Price Store (`InMemoryPriceStore`)**:
   - Backed by `ConcurrentDictionary<string, PriceTick>` for lock-free O(1) reads during order execution (`POST /api/orders`).
   - Tracks `Open`, `High`, `Low`, `Change`, `ChangePercent`, and `Direction` (`up` / `down` / `flat`) while ignoring duplicate identical ticks.

2. **High-Frequency Throttling & Backpressure**:
   - Incoming WebSocket frames update `InMemoryPriceStore` immediately and mark symbols dirty.
   - A `PeriodicTimer` loop (`UiThrottleIntervalMs`, default `150ms`) drains dirty ticks and broadcasts one batched `ReceivePrices` SignalR message so high-frequency bursts do not overwhelm the browser DOM.

3. **Authentication & Credential Hygiene**:
   - No credentials or tokens are hardcoded in source code.
   - `ActTraderAuthService` reads credentials from environment variables (`ACTTRADER_USERNAME`, `ACTTRADER_PASSWORD`) or `ActTrader:Username` / `ActTrader:Password`, or accepts session-scoped credentials via `POST /api/auth/connect` (stored in memory only).
   - Implements ActTrader's 2-step HTTP Digest challenge-response flow (`401 Unauthorized` + `WWW-Authenticate`) with MD5 and SHA-256 support plus Basic fallback.

4. **Order Execution & Position Aggregation**:
   - `Buy` orders execute at live `Ask`; `Sell` orders execute at live `Bid`.
   - Orders submitted before a live tick is available are audited as `Rejected` trades with `RejectionReason` rather than using hardcoded prices.
   - `Positions` and unrealized PnL are derived chronologically from `Filled` trades and marked to live Bid/Ask prices.
