import { useState, type FormEvent } from 'react';
import { Activity, KeyRound, RefreshCw, ShieldCheck, X } from 'lucide-react';
import { tradingApi } from '../services/api';
import type { ConnectionStatusInfo } from '../types/trading';

interface ConnectionModalProps {
  isOpen: boolean;
  status: ConnectionStatusInfo;
  onClose: () => void;
  onStatusUpdated: (next: ConnectionStatusInfo) => void;
}

export function ConnectionModal({ isOpen, status, onClose, onStatusUpdated }: ConnectionModalProps) {
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (!isOpen) return null;

  const isSimulated = status.feedMode === 'Simulated' || status.feedMode === 'SimulatedFallback';

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (!username.trim() || !password) {
      setError('Please enter both your ActTrader demo username and password.');
      return;
    }

    setSubmitting(true);
    setError(null);
    try {
      const updated = await tradingApi.connectCredentials(username.trim(), password);
      onStatusUpdated(updated);
      setPassword('');
      onClose();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to update credentials.');
    } finally {
      setSubmitting(false);
    }
  };

  const handleToggleFeedMode = async (useMockFeed: boolean) => {
    setSubmitting(true);
    setError(null);
    try {
      const updated = await tradingApi.setFeedMode(useMockFeed);
      onStatusUpdated(updated);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to switch feed mode.');
    } finally {
      setSubmitting(false);
    }
  };

  const handleReconnect = async () => {
    setSubmitting(true);
    setError(null);
    try {
      const updated = await tradingApi.reconnect();
      onStatusUpdated(updated);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Reconnect failed.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="modal-backdrop" role="dialog" aria-modal="true" aria-labelledby="conn-modal-title">
      <div className="modal-card">
        <div className="modal-header">
          <div className="modal-title-wrap">
            <KeyRound size={18} className="accent-icon" />
            <h2 id="conn-modal-title">Feed Mode &amp; ActTrader API</h2>
          </div>
          <button type="button" className="icon-btn" onClick={onClose} aria-label="Close modal">
            <X size={18} />
          </button>
        </div>

        <div className="modal-status-box">
          <div className="status-row">
            <span>Feed State:</span>
            <span className={`badge badge-${status.state.toLowerCase()}`}>{status.state}</span>
          </div>
          <div className="status-row">
            <span>Feed Mode:</span>
            <span className="pill-neutral">{status.feedMode}</span>
          </div>
          <div className="status-row">
            <span>Authenticated:</span>
            <span>{status.isAuthenticated ? 'Yes (Token active)' : 'No'}</span>
          </div>
          <div className="status-row">
            <span>Credentials Loaded:</span>
            <span>{status.hasCredentials ? 'Yes (In memory / env)' : 'Not set'}</span>
          </div>
          <p className="status-detail">{status.message}</p>
        </div>

        <div className="mode-switch-row">
          <button
            type="button"
            className={`btn btn-sm ${isSimulated ? 'btn-primary' : 'btn-secondary'}`}
            onClick={() => handleToggleFeedMode(true)}
            disabled={submitting}
          >
            <Activity size={14} /> Simulated Demo Feed
          </button>
          <button
            type="button"
            className={`btn btn-sm ${!isSimulated ? 'btn-primary' : 'btn-secondary'}`}
            onClick={() => handleToggleFeedMode(false)}
            disabled={submitting || !status.hasCredentials}
          >
            <RefreshCw size={14} /> Live ActTrader Feed
          </button>
        </div>

        <form onSubmit={handleSubmit} className="modal-form">
          <p className="helper-text">
            <ShieldCheck size={14} /> Enter API-enabled ActTrader credentials for the live WebSocket feed (held in memory only), or keep Simulated Demo Feed active when testing locally.
          </p>

          <label className="field-label">
            <span>Demo Username / Login</span>
            <input
              type="text"
              value={username}
              onChange={(e) => setUsername(e.target.value)}
              placeholder="ActTrader demo username"
              autoComplete="username"
            />
          </label>

          <label className="field-label">
            <span>Demo Password</span>
            <input
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder="Demo account password"
              autoComplete="current-password"
            />
          </label>

          {error && <div className="inline-alert inline-alert-error">{error}</div>}

          <div className="modal-actions">
            {status.hasCredentials && (
              <button
                type="button"
                className="btn btn-secondary"
                onClick={handleReconnect}
                disabled={submitting}
              >
                <RefreshCw size={15} /> Reconnect
              </button>
            )}
            <button type="submit" className="btn btn-primary" disabled={submitting}>
              {submitting ? 'Connecting...' : 'Authenticate & Connect Live'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}
