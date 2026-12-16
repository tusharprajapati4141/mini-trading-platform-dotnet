import { useState, type FormEvent } from 'react';
import { ArrowDownRight, ArrowUpRight, CheckCircle2, AlertCircle } from 'lucide-react';
import { tradingApi } from '../services/api';
import { formatPrice } from './LivePricesPanel';
import type { OrderResponse, PriceTick } from '../types/trading';

interface OrderPanelProps {
  symbols: string[];
  selectedSymbol: string;
  liveTick?: PriceTick;
  onSelectSymbol: (symbol: string) => void;
  onOrderComplete: (response: OrderResponse) => void;
}

const PRESET_QUANTITIES = [0.1, 0.5, 1.0, 5.0];

export function OrderPanel({
  symbols,
  selectedSymbol,
  liveTick,
  onSelectSymbol,
  onOrderComplete,
}: OrderPanelProps) {
  const [side, setSide] = useState<'Buy' | 'Sell'>('Buy');
  const [quantity, setQuantity] = useState<string>('1.00');
  const [submitting, setSubmitting] = useState(false);
  const [feedback, setFeedback] = useState<{ ok: boolean; text: string } | null>(null);

  const parsedQty = Number(quantity);
  const validQty = Number.isFinite(parsedQty) && parsedQty > 0;
  const executionPrice = liveTick
    ? side === 'Buy'
      ? liveTick.ask
      : liveTick.bid
    : 0;
  const estimatedValue = validQty && executionPrice > 0 ? parsedQty * executionPrice : 0;

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (!selectedSymbol || !validQty) {
      setFeedback({ ok: false, text: 'Select a valid symbol and positive quantity.' });
      return;
    }

    setSubmitting(true);
    setFeedback(null);
    try {
      const response = await tradingApi.placeOrder(selectedSymbol, side, parsedQty);
      setFeedback({ ok: response.success, text: response.message });
      onOrderComplete(response);
    } catch (err) {
      setFeedback({
        ok: false,
        text: err instanceof Error ? err.message : 'Order submission failed.',
      });
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <section className="card order-card">
      <div className="card-header">
        <div>
          <h2>Quick Trade</h2>
          <p className="card-subtitle">Executes at latest live feed price</p>
        </div>
        <span className="pill-neutral">Market Order</span>
      </div>

      <form onSubmit={handleSubmit} className="order-form">
        <label className="field-label">
          <span>Symbol</span>
          <select
            value={selectedSymbol}
            onChange={(e) => onSelectSymbol(e.target.value)}
            aria-label="Order Symbol"
          >
            {symbols.map((sym) => (
              <option key={sym} value={sym}>
                {sym}
              </option>
            ))}
          </select>
        </label>

        <div className="field-label">
          <span>Side</span>
          <div className="side-toggle">
            <button
              type="button"
              className={`side-btn side-buy ${side === 'Buy' ? 'active' : ''}`}
              onClick={() => setSide('Buy')}
            >
              <ArrowUpRight size={16} /> BUY
            </button>
            <button
              type="button"
              className={`side-btn side-sell ${side === 'Sell' ? 'active' : ''}`}
              onClick={() => setSide('Sell')}
            >
              <ArrowDownRight size={16} /> SELL
            </button>
          </div>
        </div>

        <div className="live-quote-box">
          <span className="quote-label">
            Live {side === 'Buy' ? 'Ask' : 'Bid'} Price
          </span>
          <span className={`quote-value mono ${side === 'Buy' ? 'text-up' : 'text-down'}`}>
            {liveTick ? formatPrice(executionPrice, selectedSymbol) : 'Waiting for feed...'}
          </span>
        </div>

        <label className="field-label">
          <span>Quantity</span>
          <input
            type="number"
            step="any"
            min="0.0001"
            value={quantity}
            onChange={(e) => setQuantity(e.target.value)}
            placeholder="1.00"
          />
        </label>

        <div className="preset-row">
          {PRESET_QUANTITIES.map((preset) => (
            <button
              type="button"
              key={preset}
              className="preset-btn"
              onClick={() => setQuantity(preset.toFixed(2))}
            >
              {preset.toFixed(2)}
            </button>
          ))}
        </div>

        <div className="order-summary-row">
          <span>Estimated Notional</span>
          <span className="mono strong">
            {estimatedValue > 0 ? `$${estimatedValue.toLocaleString(undefined, { maximumFractionDigits: 2 })}` : '—'}
          </span>
        </div>

        {feedback && (
          <div className={`inline-alert ${feedback.ok ? 'inline-alert-success' : 'inline-alert-error'}`}>
            {feedback.ok ? <CheckCircle2 size={15} /> : <AlertCircle size={15} />}
            <span>{feedback.text}</span>
          </div>
        )}

        <button
          type="submit"
          className={`btn btn-block ${side === 'Buy' ? 'btn-buy' : 'btn-sell'}`}
          disabled={submitting || !validQty}
        >
          {submitting ? 'Executing...' : `Place ${side} Order`}
        </button>
      </form>
    </section>
  );
}
