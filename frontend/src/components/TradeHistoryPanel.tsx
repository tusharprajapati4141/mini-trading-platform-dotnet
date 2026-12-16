import { ChevronLeft, ChevronRight, History, Trash2 } from 'lucide-react';
import { formatPrice } from './LivePricesPanel';
import type { TradesPageResponse } from '../types/trading';

interface TradeHistoryPanelProps {
  tradesPage: TradesPageResponse;
  symbolFilter: string;
  statusFilter: string;
  onSymbolFilterChange: (val: string) => void;
  onStatusFilterChange: (val: string) => void;
  onPageChange: (page: number) => void;
  onDeleteTrade: (tradeId: string) => Promise<void>;
  availableSymbols: string[];
}

export function TradeHistoryPanel({
  tradesPage,
  symbolFilter,
  statusFilter,
  onSymbolFilterChange,
  onStatusFilterChange,
  onPageChange,
  onDeleteTrade,
  availableSymbols,
}: TradeHistoryPanelProps) {
  const totalPages = Math.max(1, Math.ceil(tradesPage.totalCount / tradesPage.pageSize));

  return (
    <section className="card">
      <div className="card-header">
        <div className="card-title-group">
          <History size={18} className="accent-icon" />
          <div>
            <h2>Trade History</h2>
            <p className="card-subtitle">Persisted executions updating live without page refresh</p>
          </div>
        </div>

        <div className="toolbar-controls">
          <select
            value={symbolFilter}
            onChange={(e) => onSymbolFilterChange(e.target.value)}
            aria-label="Filter trades by symbol"
          >
            <option value="">All Symbols</option>
            {availableSymbols.map((sym) => (
              <option key={sym} value={sym}>
                {sym}
              </option>
            ))}
          </select>

          <select
            value={statusFilter}
            onChange={(e) => onStatusFilterChange(e.target.value)}
            aria-label="Filter trades by status"
          >
            <option value="">All Statuses</option>
            <option value="Filled">Filled</option>
            <option value="Rejected">Rejected</option>
          </select>
        </div>
      </div>

      {tradesPage.items.length === 0 ? (
        <div className="empty-state">
          <p className="empty-title">No trades recorded yet</p>
          <p className="empty-desc">Place a Buy or Sell order from the Quick Trade panel to see live persisted trades.</p>
        </div>
      ) : (
        <>
          <div className="table-scroll desktop-only-table">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Trade ID</th>
                  <th>Symbol</th>
                  <th>Side</th>
                  <th className="num">Quantity</th>
                  <th className="num">Price</th>
                  <th>Time</th>
                  <th>Status</th>
                  <th className="num">Action</th>
                </tr>
              </thead>
              <tbody>
                {tradesPage.items.map((trade) => (
                  <tr key={trade.tradeId}>
                    <td className="mono strong">{trade.tradeId}</td>
                    <td className="symbol-cell">{trade.symbol}</td>
                    <td>
                      <span className={`pill-side ${trade.side === 'Buy' ? 'pill-buy' : 'pill-sell'}`}>
                        {trade.side}
                      </span>
                    </td>
                    <td className="num mono">{trade.quantity.toFixed(2)}</td>
                    <td className="num mono">
                      {trade.price > 0 ? formatPrice(trade.price, trade.symbol) : '—'}
                    </td>
                    <td className="mono muted">{new Date(trade.timestamp).toLocaleString()}</td>
                    <td>
                      <span
                        className={`pill-status ${trade.status === 'Filled' ? 'pill-filled' : 'pill-rejected'}`}
                        title={trade.rejectionReason ?? undefined}
                      >
                        {trade.status}
                      </span>
                    </td>
                    <td className="num">
                      <button
                        type="button"
                        className="icon-btn delete-btn"
                        onClick={() => void onDeleteTrade(trade.tradeId)}
                        title={`Delete ${trade.tradeId}`}
                        aria-label={`Delete trade ${trade.tradeId}`}
                      >
                        <Trash2 size={14} />
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div className="mobile-cards-list">
            {tradesPage.items.map((trade) => (
              <div key={trade.tradeId} className="mobile-trade-card">
                <div className="mpc-top">
                  <span className="mono strong">{trade.tradeId} · {trade.symbol}</span>
                  <div className="mpc-top-actions">
                    <span className={`pill-status ${trade.status === 'Filled' ? 'pill-filled' : 'pill-rejected'}`}>
                      {trade.status}
                    </span>
                    <button
                      type="button"
                      className="icon-btn delete-btn"
                      onClick={() => void onDeleteTrade(trade.tradeId)}
                      aria-label={`Delete trade ${trade.tradeId}`}
                    >
                      <Trash2 size={14} />
                    </button>
                  </div>
                </div>
                <div className="mpc-grid">
                  <div>
                    <span className="mpc-label">Side</span>
                    <span className={trade.side === 'Buy' ? 'text-up strong' : 'text-down strong'}>{trade.side}</span>
                  </div>
                  <div>
                    <span className="mpc-label">Qty</span>
                    <span className="mono">{trade.quantity.toFixed(2)}</span>
                  </div>
                  <div>
                    <span className="mpc-label">Price</span>
                    <span className="mono">{trade.price > 0 ? formatPrice(trade.price, trade.symbol) : '—'}</span>
                  </div>
                </div>
                <div className="mpc-foot muted">{new Date(trade.timestamp).toLocaleString()}</div>
              </div>
            ))}
          </div>

          <div className="pagination-row">
            <span className="muted">
              Showing {tradesPage.items.length} of {tradesPage.totalCount} trades
            </span>
            <div className="pagination-btns">
              <button
                type="button"
                className="btn btn-secondary btn-sm"
                disabled={tradesPage.page <= 1}
                onClick={() => onPageChange(tradesPage.page - 1)}
              >
                <ChevronLeft size={14} /> Prev
              </button>
              <span className="mono">
                {tradesPage.page} / {totalPages}
              </span>
              <button
                type="button"
                className="btn btn-secondary btn-sm"
                disabled={tradesPage.page >= totalPages}
                onClick={() => onPageChange(tradesPage.page + 1)}
              >
                Next <ChevronRight size={14} />
              </button>
            </div>
          </div>
        </>
      )}
    </section>
  );
}
