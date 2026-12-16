import { useState, type FormEvent } from 'react';
import { BarChart3 } from 'lucide-react';

interface LoginScreenProps {
  onLogin: (username: string) => void;
}

export function LoginScreen({ onLogin }: LoginScreenProps) {
  const [username, setUsername] = useState('trader1');
  const [password, setPassword] = useState('demo1234');
  const [error, setError] = useState('');

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault();
    if (!username.trim() || !password.trim()) {
      setError('Enter a username and password to continue.');
      return;
    }
    onLogin(username.trim());
  };

  return (
    <div className="login-shell">
      <div className="login-card">
        <div className="login-brand">
          <div className="brand-logo">
            <BarChart3 size={22} />
          </div>
          <div>
            <div className="brand-name">Mini Trading</div>
            <div className="brand-sub">Real-Time Trading Terminal (.NET 8 + SignalR)</div>
          </div>
        </div>

        <h1>Sign in</h1>
        <p className="login-sub">Enter any demo trader name to open the live dashboard.</p>

        <form onSubmit={handleSubmit} className="order-form">
          <label className="field-label">
            <span>Trader Username</span>
            <input
              type="text"
              value={username}
              onChange={(e) => setUsername(e.target.value)}
              placeholder="trader1"
              autoFocus
            />
          </label>

          <label className="field-label">
            <span>Password</span>
            <input
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder="••••••••"
            />
          </label>

          {error && <div className="inline-alert inline-alert-error">{error}</div>}

          <button type="submit" className="btn btn-primary btn-block">
            Open Trading Terminal
          </button>
        </form>

        <p className="login-foot">
          Demo terminal login — ActTrader API feed mode &amp; credentials are configured cleanly in backend config / API Setup.
        </p>
      </div>
    </div>
  );
}
