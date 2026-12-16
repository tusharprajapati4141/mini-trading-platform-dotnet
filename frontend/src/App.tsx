import { useCallback, useEffect, useMemo, useState } from 'react';
import {
  Activity,
  BarChart3,
  History,
  KeyRound,
  Layers,
  LogOut,
  Menu,
  RefreshCw,
  Wifi,
  WifiOff,
  X,
} from 'lucide-react';
import { ConnectionModal } from './components/ConnectionModal';
import { LivePricesPanel } from './components/LivePricesPanel';
import { LoginScreen } from './components/LoginScreen';
import { OrderPanel } from './components/OrderPanel';
import { PositionsPanel } from './components/PositionsPanel';
import { TradeHistoryPanel } from './components/TradeHistoryPanel';
import { useTradingHub } from './hooks/useTradingHub';
import { tradingApi } from './services/api';
import type { OrderResponse, TradesPageResponse } from './types/trading';

type NavTab = 'dashboard' | 'trades' | 'positions';

const SESSION_USER_KEY = 'mini_trading_user';

export function App() {
  const [currentUser, setCurrentUser] = useState<string | null>(() => {
    try {
      return sessionStorage.getItem(SESSION_USER_KEY);
    } catch {
      return null;
    }
  });

  const {
    connectionStatus,
    setConnectionStatus,
    prices,
    pricesMap,
    flashMap,
    latestTrade,
    deletedTradeSignal,
    positions,
    signalrConnected,
    refreshPositions,
  } = useTradingHub();

  const [activeTab, setActiveTab] = useState<NavTab>('dashboard');
  const [mobileNavOpen, setMobileNavOpen] = useState(false);
  const [connModalOpen, setConnModalOpen] = useState(false);

  const [selectedSymbol, setSelectedSymbol] = useState('BTC-USD');
  const [tradesPage, setTradesPage] = useState<TradesPageResponse>({
    items: [],
    totalCount: 0,
    page: 1,
    pageSize: 10,
    totalTradesToday: 0,
  });
  const [symbolFilter, setSymbolFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState('');

  const availableSymbols = useMemo(() => {
    const merged = new Set<string>([
      ...connectionStatus.subscribedSymbols,
      ...prices.map((p) => p.symbol),
    ]);
    return Array.from(merged).sort();
  }, [connectionStatus.subscribedSymbols, prices]);

  useEffect(() => {
    if (availableSymbols.length > 0 && !availableSymbols.includes(selectedSymbol)) {
      setSelectedSymbol(availableSymbols[0]);
    }
  }, [availableSymbols, selectedSymbol]);

  const loadTrades = useCallback(
    async (page = tradesPage.page) => {
      try {
        const res = await tradingApi.getTrades({
          symbol: symbolFilter || undefined,
          status: statusFilter || undefined,
          page,
          pageSize: 10,
        });
        setTradesPage(res);
      } catch {
        // Ignore transient startup errors; status banner already reflects connectivity
      }
    },
    [symbolFilter, statusFilter, tradesPage.page]
  );

  useEffect(() => {
    if (!currentUser) return;
    void loadTrades(1);
  }, [currentUser, symbolFilter, statusFilter]);

  useEffect(() => {
    if (currentUser && (latestTrade || deletedTradeSignal > 0)) {
      void loadTrades(1);
    }
  }, [currentUser, latestTrade, deletedTradeSignal]);

  const handleLogin = (username: string) => {
    try {
      sessionStorage.setItem(SESSION_USER_KEY, username);
    } catch {
      // Ignore storage failures
    }
    setCurrentUser(username);
  };

  const handleLogout = () => {
    try {
      sessionStorage.removeItem(SESSION_USER_KEY);
    } catch {
      // Ignore storage failures
    }
    setCurrentUser(null);
  };

  const handleOrderComplete = (_res: OrderResponse) => {
    void loadTrades(1);
    void refreshPositions();
  };

  const handleDeleteTrade = async (tradeId: string) => {
    await tradingApi.deleteTrade(tradeId);
    await loadTrades(tradesPage.page);
    await refreshPositions();
  };

  const handleSubscribe = async (symbol: string) => {
    const updated = await tradingApi.subscribeSymbols([symbol]);
    setConnectionStatus(updated);
    setSelectedSymbol(symbol);
  };

  const handleUnsubscribe = async (symbol: string) => {
    const updated = await tradingApi.unsubscribeSymbols([symbol]);
    setConnectionStatus(updated);
  };

  if (!currentUser) {
    return <LoginScreen onLogin={handleLogin} />;
  }

  const stateClass = connectionStatus.state.toLowerCase();

  return (
    <div className="app-shell">
      {/* Mobile Header */}
      <header className="mobile-header">
        <button
          type="button"
          className="icon-btn"
          onClick={() => setMobileNavOpen(true)}
          aria-label="Open navigation menu"
        >
          <Menu size={20} />
        </button>
        <div className="brand-inline">
          <BarChart3 size={18} className="accent-icon" />
          <span>Mini Trading</span>
        </div>
        <button
          type="button"
          className={`badge badge-${stateClass}`}
          onClick={() => setConnModalOpen(true)}
        >
          {connectionStatus.state}
        </button>
      </header>

      {/* Mobile Drawer Overlay */}
      {mobileNavOpen && (
        <div className="drawer-backdrop" onClick={() => setMobileNavOpen(false)} />
      )}

      {/* Sidebar */}
      <aside className={`sidebar ${mobileNavOpen ? 'sidebar-open' : ''}`}>
        <div className="sidebar-brand">
          <div className="brand-logo">
            <BarChart3 size={22} />
          </div>
          <div>
            <div className="brand-name">Mini Trading</div>
            <div className="brand-sub">{connectionStatus.feedMode} Feed</div>
          </div>
          <button
            type="button"
            className="icon-btn mobile-close-btn"
            onClick={() => setMobileNavOpen(false)}
            aria-label="Close navigation menu"
          >
            <X size={18} />
          </button>
        </div>

        <nav className="sidebar-nav" aria-label="Primary Navigation">
          <button
            type="button"
            className={`nav-item ${activeTab === 'dashboard' ? 'active' : ''}`}
            onClick={() => {
              setActiveTab('dashboard');
              setMobileNavOpen(false);
            }}
          >
            <Activity size={17} /> Dashboard
          </button>
          <button
            type="button"
            className={`nav-item ${activeTab === 'trades' ? 'active' : ''}`}
            onClick={() => {
              setActiveTab('trades');
              setMobileNavOpen(false);
            }}
          >
            <History size={17} /> Trade History
          </button>
          <button
            type="button"
            className={`nav-item ${activeTab === 'positions' ? 'active' : ''}`}
            onClick={() => {
              setActiveTab('positions');
              setMobileNavOpen(false);
            }}
          >
            <Layers size={17} /> Positions
          </button>
          <button
            type="button"
            className="nav-item"
            onClick={() => {
              setConnModalOpen(true);
              setMobileNavOpen(false);
            }}
          >
            <KeyRound size={17} /> Feed &amp; API Setup
          </button>
        </nav>

        <div className="sidebar-footer">
          <div className="conn-box">
            <div className="conn-box-top">
              <span className={`dot dot-${stateClass}`} />
              <span className="strong">{connectionStatus.state}</span>
              <span className="signalr-pill" title="Frontend SignalR transport">
                {signalrConnected ? <Wifi size={12} /> : <WifiOff size={12} />}
                SignalR
              </span>
            </div>
            <p className="conn-msg">{connectionStatus.message}</p>
            <div className="conn-meta">
              <span>Symbols: {prices.length}/{connectionStatus.subscribedSymbols.length}</span>
              <span>Mode: {connectionStatus.feedMode}</span>
            </div>
            <div className="conn-actions">
              <button
                type="button"
                className="btn btn-secondary btn-sm btn-block"
                onClick={() => setConnModalOpen(true)}
              >
                <KeyRound size={13} /> Feed Settings
              </button>
              <button
                type="button"
                className="btn btn-secondary btn-sm"
                onClick={() => void tradingApi.reconnect().then(setConnectionStatus)}
                title="Reconnect feed"
                aria-label="Reconnect feed"
              >
                <RefreshCw size={13} />
              </button>
            </div>
          </div>
        </div>
      </aside>

      {/* Main Content */}
      <main className="main-content">
        <div className="topbar">
          <div>
            <h1>Real-Time Trading Dashboard</h1>
            <p className="topbar-sub">
              Signed in as <strong>{currentUser}</strong> · {connectionStatus.feedMode} stream · SQLite trade storage
            </p>
          </div>
          <div className="topbar-right">
            <span className={`badge badge-${stateClass}`}>
              <span className={`dot dot-${stateClass}`} />
              {connectionStatus.state} ({connectionStatus.feedMode})
            </span>
            <button
              type="button"
              className="btn btn-secondary btn-sm"
              onClick={() => setConnModalOpen(true)}
            >
              <KeyRound size={14} /> API Setup
            </button>
            <button
              type="button"
              className="btn btn-secondary btn-sm"
              onClick={handleLogout}
            >
              <LogOut size={14} /> Log out
            </button>
          </div>
        </div>

        {/* KPI Row */}
        <section className="kpi-grid">
          <div className="kpi-card">
            <span className="kpi-label">Total Trades Today</span>
            <span className="kpi-value mono">{tradesPage.totalTradesToday}</span>
          </div>
          <div className="kpi-card">
            <span className="kpi-label">Open Positions</span>
            <span className="kpi-value mono">{positions.openPositionsCount}</span>
          </div>
          <div className="kpi-card">
            <span className="kpi-label">Unrealized P/L</span>
            <span
              className={`kpi-value mono ${
                positions.totalUnrealizedPnl >= 0 ? 'text-up' : 'text-down'
              }`}
            >
              {positions.totalUnrealizedPnl >= 0 ? '+' : ''}$
              {positions.totalUnrealizedPnl.toFixed(4)}
            </span>
          </div>
          <div className="kpi-card">
            <span className="kpi-label">Active Instruments</span>
            <span className="kpi-value mono">
              {prices.length} / {connectionStatus.subscribedSymbols.length}
            </span>
          </div>
        </section>

        {activeTab === 'dashboard' && (
          <>
            <div className="dashboard-primary-grid">
              <LivePricesPanel
                prices={prices}
                flashMap={flashMap}
                selectedSymbol={selectedSymbol}
                connectionStatus={connectionStatus}
                onSelectSymbol={setSelectedSymbol}
                onSubscribe={handleSubscribe}
                onUnsubscribe={handleUnsubscribe}
                onOpenConnect={() => setConnModalOpen(true)}
              />

              <OrderPanel
                symbols={availableSymbols}
                selectedSymbol={selectedSymbol}
                liveTick={pricesMap[selectedSymbol]}
                onSelectSymbol={setSelectedSymbol}
                onOrderComplete={handleOrderComplete}
              />
            </div>

            <div className="dashboard-secondary-grid">
              <TradeHistoryPanel
                tradesPage={tradesPage}
                symbolFilter={symbolFilter}
                statusFilter={statusFilter}
                onSymbolFilterChange={setSymbolFilter}
                onStatusFilterChange={setStatusFilter}
                onPageChange={(page) => void loadTrades(page)}
                onDeleteTrade={handleDeleteTrade}
                availableSymbols={availableSymbols}
              />

              <PositionsPanel positionsResponse={positions} />
            </div>
          </>
        )}

        {activeTab === 'trades' && (
          <TradeHistoryPanel
            tradesPage={tradesPage}
            symbolFilter={symbolFilter}
            statusFilter={statusFilter}
            onSymbolFilterChange={setSymbolFilter}
            onStatusFilterChange={setStatusFilter}
            onPageChange={(page) => void loadTrades(page)}
            onDeleteTrade={handleDeleteTrade}
            availableSymbols={availableSymbols}
          />
        )}

        {activeTab === 'positions' && <PositionsPanel positionsResponse={positions} />}
      </main>

      <ConnectionModal
        isOpen={connModalOpen}
        status={connectionStatus}
        onClose={() => setConnModalOpen(false)}
        onStatusUpdated={setConnectionStatus}
      />
    </div>
  );
}

export default App;
