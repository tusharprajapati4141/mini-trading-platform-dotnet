import { Layers } from 'lucide-react';
import { formatPrice } from './LivePricesPanel';
import type { PositionsResponse } from '../types/trading';

interface PositionsPanelProps {
  positionsResponse: PositionsResponse;
}

export function PositionsPanel({ positionsResponse }: PositionsPanelProps) {
  const { positions, totalUnrealizedPnl } = positionsResponse;

  return (
    <section className="card">
      <div className="card-header">
        <div className="card-title-group">
          <Layers size={18} className="accent-icon" />
          <div>
            <h2>Positions Summary</h2>
            <p className="card-subtitle">Net exposure and live unrealized PnL</p>
          </div>
        </div>

        <div className="total-pnl-badge">
          <span className="muted">Total Unrealized P/L:</span>
          <span className={`mono strong ${totalUnrealizedPnl >= 0 ? 'text-up' : 'text-down'}`}>
            {totalUnrealizedPnl >= 0 ? '+' : ''}${totalUnrealizedPnl.toFixed(4)}
          </span>
        </div>
      </div>

      {positions.length === 0 ? (
        <div className="empty-state">
          <p className="empty-title">No open positions</p>
          <p className="empty-desc">Net positions and live unrealized P/L appear here once trades are filled.</p>
        </div>
      ) : (
        <>
          <div className="table-scroll desktop-only-table">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Symbol</th>
                  <th>Side</th>
                  <th className="num">Net Qty</th>
                  <th className="num">Avg Price</th>
                  <th className="num">Current Price</th>
                  <th className="num">Unrealized P/L</th>
                  <th className="num">P/L %</th>
                </tr>
              </thead>
              <tbody>
                {positions.map((pos) => (
                  <tr key={pos.symbol}>
                    <td className="symbol-cell">{pos.symbol}</td>
                    <td>
                      <span className={`pill-side ${pos.side === 'Long' ? 'pill-buy' : 'pill-sell'}`}>
                        {pos.side}
                      </span>
                    </td>
                    <td className="num mono">{pos.netPosition.toFixed(2)}</td>
                    <td className="num mono">{formatPrice(pos.avgEntryPrice, pos.symbol)}</td>
                    <td className="num mono">{formatPrice(pos.currentPrice, pos.symbol)}</td>
                    <td className={`num mono strong ${pos.unrealizedPnl >= 0 ? 'text-up' : 'text-down'}`}>
                      {pos.unrealizedPnl >= 0 ? '+' : ''}${pos.unrealizedPnl.toFixed(4)}
                    </td>
                    <td className={`num mono ${pos.unrealizedPnlPercent >= 0 ? 'text-up' : 'text-down'}`}>
                      {pos.unrealizedPnlPercent >= 0 ? '+' : ''}
                      {pos.unrealizedPnlPercent.toFixed(2)}%
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div className="mobile-cards-list">
            {positions.map((pos) => (
              <div key={pos.symbol} className="mobile-trade-card">
                <div className="mpc-top">
                  <span className="symbol-cell">{pos.symbol} · {pos.side}</span>
                  <span className={`mono strong ${pos.unrealizedPnl >= 0 ? 'text-up' : 'text-down'}`}>
                    {pos.unrealizedPnl >= 0 ? '+' : ''}${pos.unrealizedPnl.toFixed(4)}
                  </span>
                </div>
                <div className="mpc-grid">
                  <div>
                    <span className="mpc-label">Net Qty</span>
                    <span className="mono">{pos.netPosition.toFixed(2)}</span>
                  </div>
                  <div>
                    <span className="mpc-label">Avg Entry</span>
                    <span className="mono">{formatPrice(pos.avgEntryPrice, pos.symbol)}</span>
                  </div>
                  <div>
                    <span className="mpc-label">Mark</span>
                    <span className="mono">{formatPrice(pos.currentPrice, pos.symbol)}</span>
                  </div>
                </div>
              </div>
            ))}
          </div>
        </>
      )}
    </section>
  );
}
