# Real-Time Mini Trading Platform

A full-stack real-time trading prototype built with **ASP.NET Core 8.0 Web API + SignalR + EF Core (SQLite)** and **React 18 + TypeScript + Vite**.

It authenticates against the ActTrader REST API using HTTP Digest Authentication, connects to the live ActTrader WebSocket price feed, throttles high-frequency ticks to the UI over SignalR without page reloads, executes Buy/Sell market orders at the latest live price, persists trades in SQLite, and computes live net positions and unrealized PnL.

---

## Selected Instruments

Configured in `src/TradingPlatform.Api/appsettings.json` (`ActTrader:DefaultInstruments`) and dynamically extensible at runtime via the dashboard or `POST /api/prices/subscribe`:

- `EURUSD` (FX)
- `GBPUSD` (FX)
- `USDJPY` (FX)
- `BTCUSD` (Crypto)
- `UKOIL` (Commodities)
- `USDCHF` (FX)

---

## Prerequisites

- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Node.js 20+](https://nodejs.org/) (only required when developing or rebuilding the frontend)
- Free Capital Street FX Demo Account credentials from [https://www.capitalstreetfx.com/open-an-account/](https://www.capitalstreetfx.com/open-an-account/)

---

## Setup & Run Instructions

### 1. Feed Mode & Credentials (Zero-401 Local Demo + Live ActTrader Support)

By default (`ActTrader:UseMockFeed = true` in `appsettings.json`), the platform starts immediately with a **Simulated Demo Feed** so evaluators and local developers can test streaming prices, green/red flashes, Buy/Sell execution, SQLite trade storage, and live PnL with zero external credentials.

To connect to the **Live ActTrader Feed**:

```powershell
$env:ACTTRADER_USERNAME = "your_demo_username"
$env:ACTTRADER_PASSWORD = "your_demo_password"
$env:USE_MOCK_FEED = "false"
```

> If `AutoFallbackToMockOnAuthError` is `true` (default) and a self-registered demo account returns `401 access_denied` (`code 236`), the backend logs the reason and seamlessly falls back to the Simulated Demo Feed so the UI stays `Connected` without blocking. You can also enter credentials or switch between **Simulated Demo Feed** and **Live ActTrader Feed** at runtime via the **API Setup** modal.

### 2. Build Frontend Assets (Optional — already prebuilt into `wwwroot`)

```powershell
cd frontend
npm install
npm run build
cd ..
```

### 3. Run the Backend + Dashboard

```powershell
dotnet run --project src/TradingPlatform.Api/TradingPlatform.Api.csproj
```

- **Trading Dashboard**: `http://localhost:5199`
- **Swagger / OpenAPI Docs**: `http://localhost:5199/swagger`

#### Optional: Run Frontend in Vite Dev Mode (Hot Reload)

```powershell
cd frontend
npm run dev
```

Vite serves on `http://localhost:5173` and proxies `/api` and `/hubs` to `http://localhost:5199`.

### 4. Run with Docker

```bash
cp .env.example .env
# Edit .env with your demo credentials
docker compose up --build
```

Open `http://localhost:5199`.

---

## Running Unit Tests

```powershell
dotnet test
```

The `TradingPlatform.Tests` xUnit suite verifies:
- RFC 2617 HTTP Digest challenge parsing, MD5 response hashing, and ActTrader JSON token extraction (`DigestAuthHelperTests`)
- ActTrader WebSocket ticker JSON parsing and malformed/non-ticker resilience (`ActTraderTickerParserTests`)
- Thread-safe `InMemoryPriceStore` tick tracking, High/Low, Change %, and dirty-batch throttling (`InMemoryPriceStoreTests`)
- `TradingService` live-price order execution, invalid quantity rejection, missing-price rejection audit records, and weighted-average position/PnL calculation against an in-memory SQLite database (`TradingServiceTests`)

---

## API Endpoints

| Method | Endpoint | Purpose |
| :--- | :--- | :--- |
| `GET` | `/api/health` | Backend health, auth state, WebSocket connection state, active symbols |
| `GET` | `/api/prices` | Latest in-memory prices per subscribed instrument |
| `POST` | `/api/prices/subscribe` | Subscribe to additional instruments (`{ "symbols": ["ETH-USD"] }`) |
| `POST` | `/api/prices/unsubscribe` | Unsubscribe from instruments |
| `POST` | `/api/orders` | Execute Buy/Sell market order at latest live price and persist trade |
| `GET` | `/api/trades` | Paginated & filterable trade history (`symbol`, `side`, `status`, `page`, `pageSize`) |
| `DELETE` | `/api/trades/{tradeId}` | Delete a persisted trade and recalculate positions |
| `GET` | `/api/positions` | Net open positions and live unrealized PnL |
| `GET` | `/api/auth/status` | Current authentication & WebSocket connection metadata (no secrets exposed) |
| `POST` | `/api/auth/connect` | Supply session demo credentials in memory and trigger immediate live connect |
| `POST` | `/api/auth/feed-mode` | Switch between Simulated Demo Feed and Live ActTrader Feed |
| `POST` | `/api/auth/reconnect` | Force token refresh and WebSocket reconnect |
| `WS` | `/hubs/trading` | SignalR hub pushing `ReceivePrices`, `ReceiveConnectionStatus`, `ReceiveTradeExecuted`, `ReceivePositions` |

---

## Database Schema

`db/schema.sql` contains the SQLite `Trades` table definition and indexes. At runtime, `TradingDbContext` automatically initializes `trading.db` on startup via `Database.EnsureCreated()`.

---

## API Assumptions & Known Limitations

1. **ActTrader Demo vs Production Endpoints & Authentication**:
   - The assignment PDF lists `http://s138.acttrader.com:10138/api/v2/auth/token` and `ws://s138.acttrader.com:22138/ws?token={TOKEN}` (production ports), while Capital Street FX Demo accounts authenticate against `http://s138.acttrader.com:11138/api/v2/auth/token` (`GET` with HTTP Digest Auth, returning `{ "success": true, "message": "token", "result": "<token>" }`) and stream on `ws://s138.acttrader.com:23138/ws?token={TOKEN}`. Both are configurable via `ActTrader:AuthEndpoint` / `ActTrader:WebSocketEndpoint` or environment variables.
2. **Demo WebSocket Placeholder Zero Ticks & Fallback**:
   - Verified live against `ws://s138.acttrader.com:23138/ws?token={TOKEN}` that the demo feed currently emits `{ "event": "ticker", "payload": [{ "m": "EURUSD", "time": "...", "bid": 0, "ask": 0, "high": 0, "low": 0 }] }` placeholder quotes. `ActTraderTickerParser` filters zero-price placeholders and `ActTraderWebSocketService` keeps the live authenticated WebSocket open while supplementing simulated ticks when `AutoFallbackToMockOnAuthError = true` (switching seamlessly to live quotes whenever non-zero ticks arrive).
3. **Local Prototype Execution Engine**: Orders are validated and executed locally in `TradingService` against the latest live feed price and persisted in SQLite (`Trades` table) rather than routing live broker orders via ActTrader's `placemarket` endpoint, matching the assignment's prototype scope.
4. **No Hardcoded Prices**: If the WebSocket feed is disconnected or has not yet received a tick for a symbol, orders for that symbol are cleanly rejected (`Status = "Rejected"`) and logged rather than falling back to static/mock prices.
