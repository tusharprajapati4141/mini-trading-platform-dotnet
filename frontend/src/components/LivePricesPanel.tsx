import { useMemo, useState, type FormEvent } from 'react';
import { Activity, Plus, Search, X } from 'lucide-react';
import type { FlashMap } from '../hooks/useTradingHub';
import type { ConnectionStatusInfo, PriceTick } from '../types/trading';

interface LivePricesPanelProps {
  prices: PriceTick[];
  flashMap: FlashMap;
  selectedSymbol: string;
  connectionStatus: ConnectionStatusInfo;
  onSelectSymbol: (symbol: string) => void;
  onSubscribe: (symbol: string) => Promise<void>;
  onUnsubscribe: (symbol: string) => Promise<void>;
  onOpenConnect: () => void;
}

export function formatPrice(value: number, symbol: string): string {
  if (!Number.isFinite(value) || value === 0) return '—';
  if (symbol.includes('JPY')) return value.toFixed(3);
  if (symbol.includes('BTC') || symbol.includes('ETH') || value >= 1000) return value.toFixed(2);
  if (value >= 10) return value.toFixed(3);
  return value.toFixed(5);
}

export function LivePricesPanel({
  prices,
  flashMap,
  selectedSymbol,
  connectionStatus,
  onSelectSymbol,
  onSubscribe,
  onUnsubscribe,
  onOpenConnect,
}: LivePricesPanelProps) {
  const [search, setSearch] = useState('');
  const [newSymbol, setNewSymbol] = useState('');
  const [busy, setBusy] = useState(false);

  const filteredPrices = useMemo(() => {
    const q = search.trim().toUpperCase();
    if (!q) return prices;
    return prices.filter((p) => p.symbol.toUpperCase().includes(q));
  }, [prices, search]);

  const handleAddSymbol = async (e: FormEvent) => {
    e.preventDefault();
    const sym = newSymbol.trim().toUpperCase();
    if (!sym) return;
    setBusy(true);
    try {
      await onSubscribe(sym);
      setNewSymbol('');
    } finally {
      setBusy(false);
    }
  };

  return (
    <section className="card">
      <div className="card-header">
        <div className="card-title-group">
          <Activity size={18} className="accent-icon" />
          <div>
            <h2>Live Prices</h2>
            <p className="card-subtitle">Real-time ActTrader feed via SignalR (throttled)</p>
          </div>
        </div>

        <div className="toolbar-controls">
          <div className="search-input-wrap">
            <Search size={14} />
            <input
              type="text"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              placeholder="Search symbol..."
              aria-label="Search symbol"
            />
          </div>

          <form onSubmit={handleAddSymbol} className="subscribe-form">
            <input
              type="text"
              value={newSymbol}
              onChange={(e) => setNewSymbol(e.target.value)}
              placeholder="Add symbol (e.g. ETH-USD)"
              aria-label="Add symbol"
            />
            <button type="submit" className="btn btn-secondary btn-sm" disabled={busy || !newSymbol.trim()}>
              <Plus size={14} /> Add
            </button>
          </form>
        </div>
      </div>

      <div className="chips-row">
        <span className="chips-label">Subscribed:</span>
        {connectionStatus.subscribedSymbols.map((sym) => (
          <span
            key={sym}
            className={`symbol-chip ${selectedSymbol === sym ? 'symbol-chip-active' : ''}`}
          >
            <button type="button" className="chip-select" onClick={() => onSelectSymbol(sym)}>
              {sym}
            </button>
            {connectionStatus.subscribedSymbols.length > 1 && (
              <button
                type="button"
                className="chip-remove"
                onClick={() => void onUnsubscribe(sym)}
                title={`Unsubscribe ${sym}`}
                aria-label={`Unsubscribe ${sym}`}
              >
                <X size={11} />
              </button>
            )}
          </span>
        ))}
      </div>

      {filteredPrices.length === 0 ? (
        <div className="empty-state">
          <p className="empty-title">
            {connectionStatus.state === 'Connected'
              ? 'Waiting for incoming ticker messages...'
              : 'Live price feed is not streaming yet'}
          </p>
          <p className="empty-desc">{connectionStatus.message}</p>
          {!connectionStatus.hasCredentials && (
            <button type="button" className="btn btn-primary btn-sm" onClick={onOpenConnect}>
              Connect Demo Account
            </button>
          )}
        </div>
      ) : (
        <>
          {/* Desktop & Tablet Table */}
          <div className="table-scroll desktop-only-table">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Symbol</th>
                  <th className="num">Bid</th>
                  <th className="num">Ask</th>
                  <th className="num">Last Price</th>
                  <th className="num">Change %</th>
                  <th className="num">High</th>
                  <th className="num">Low</th>
                  <th className="num">Time</th>
                </tr>
              </thead>
              <tbody>
                {filteredPrices.map((tick) => {
                  const flash = flashMap[tick.symbol];
                  const flashClass = flash === 'up' ? 'flash-up' : flash === 'down' ? 'flash-down' : '';
                  const isSelected = selectedSymbol === tick.symbol;
                  return (
                    <tr
                      key={tick.symbol}
                      className={`clickable-row ${isSelected ? 'selected-row' : ''} ${flashClass}`}
                      onClick={() => onSelectSymbol(tick.symbol)}
                    >
                      <td className="symbol-cell">{tick.symbol}</td>
                      <td className="num mono">{formatPrice(tick.bid, tick.symbol)}</td>
                      <td className="num mono">{formatPrice(tick.ask, tick.symbol)}</td>
                      <td className={`num mono strong ${tick.direction === 'up' ? 'text-up' : tick.direction === 'down' ? 'text-down' : ''}`}>
                        {formatPrice(tick.lastPrice, tick.symbol)}
                      </td>
                      <td className={`num mono ${tick.changePercent >= 0 ? 'text-up' : 'text-down'}`}>
                        {tick.changePercent >= 0 ? '+' : ''}
                        {tick.changePercent.toFixed(2)}%
                      </td>
                      <td className="num mono muted">{formatPrice(tick.high, tick.symbol)}</td>
                      <td className="num mono muted">{formatPrice(tick.low, tick.symbol)}</td>
                      <td className="num mono muted">
                        {new Date(tick.timestamp).toLocaleTimeString()}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>

          {/* Mobile Card Layout (< 640px) */}
          <div className="mobile-cards-list">
            {filteredPrices.map((tick) => {
              const flash = flashMap[tick.symbol];
              const flashClass = flash === 'up' ? 'flash-up' : flash === 'down' ? 'flash-down' : '';
              const isSelected = selectedSymbol === tick.symbol;
              return (
                <button
                  type="button"
                  key={tick.symbol}
                  className={`mobile-price-card ${isSelected ? 'selected-row' : ''} ${flashClass}`}
                  onClick={() => onSelectSymbol(tick.symbol)}
                >
                  <div className="mpc-top">
                    <span className="symbol-cell">{tick.symbol}</span>
                    <span className={`mono ${tick.changePercent >= 0 ? 'text-up' : 'text-down'}`}>
                      {tick.changePercent >= 0 ? '+' : ''}
                      {tick.changePercent.toFixed(2)}%
                    </span>
                  </div>
                  <div className="mpc-grid">
                    <div>
                      <span className="mpc-label">Bid</span>
                      <span className="mono">{formatPrice(tick.bid, tick.symbol)}</span>
                    </div>
                    <div>
                      <span className="mpc-label">Ask</span>
                      <span className="mono">{formatPrice(tick.ask, tick.symbol)}</span>
                    </div>
                    <div>
                      <span className="mpc-label">Last</span>
                      <span className="mono strong">{formatPrice(tick.lastPrice, tick.symbol)}</span>
                    </div>
                  </div>
                </button>
              );
            })}
          </div>
        </>
      )}
    </section>
  );
}
