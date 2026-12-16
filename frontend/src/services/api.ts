import type {
  ConnectionStatusInfo,
  OrderResponse,
  PositionsResponse,
  PriceTick,
  TradesPageResponse,
} from '../types/trading';

const API_BASE = '/api';

async function requestJson<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`${API_BASE}${path}`, {
    headers: {
      'Content-Type': 'application/json',
      ...(init?.headers ?? {}),
    },
    ...init,
  });

  const text = await response.text();
  const data = text ? JSON.parse(text) : null;

  if (!response.ok) {
    if (data && typeof data === 'object' && 'trade' in data) {
      return data as T;
    }
    const msg =
      (data && typeof data === 'object' && ('message' in data || 'title' in data)
        ? (data.message ?? data.title)
        : null) || `Request failed (${response.status})`;
    throw new Error(String(msg));
  }

  return data as T;
}

export const tradingApi = {
  getHealth: () =>
    requestJson<{ status: string; connection: ConnectionStatusInfo; liveSymbolsCount: number; serverTime: string }>(
      '/health'
    ),

  getPrices: () => requestJson<PriceTick[]>('/prices'),

  subscribeSymbols: (symbols: string[]) =>
    requestJson<ConnectionStatusInfo>('/prices/subscribe', {
      method: 'POST',
      body: JSON.stringify({ symbols }),
    }),

  unsubscribeSymbols: (symbols: string[]) =>
    requestJson<ConnectionStatusInfo>('/prices/unsubscribe', {
      method: 'POST',
      body: JSON.stringify({ symbols }),
    }),

  placeOrder: (symbol: string, side: 'Buy' | 'Sell', quantity: number) =>
    requestJson<OrderResponse>('/orders', {
      method: 'POST',
      body: JSON.stringify({ symbol, side, quantity }),
    }),

  getTrades: (params?: { symbol?: string; side?: string; status?: string; page?: number; pageSize?: number }) => {
    const query = new URLSearchParams();
    if (params?.symbol) query.set('symbol', params.symbol);
    if (params?.side) query.set('side', params.side);
    if (params?.status) query.set('status', params.status);
    if (params?.page) query.set('page', String(params.page));
    if (params?.pageSize) query.set('pageSize', String(params.pageSize));
    const qs = query.toString();
    return requestJson<TradesPageResponse>(`/trades${qs ? `?${qs}` : ''}`);
  },

  getPositions: () => requestJson<PositionsResponse>('/positions'),

  deleteTrade: (tradeId: string) =>
    requestJson<{ deleted: string }>(`/trades/${encodeURIComponent(tradeId)}`, {
      method: 'DELETE',
    }),

  connectCredentials: (username: string, password: string) =>
    requestJson<ConnectionStatusInfo>('/auth/connect', {
      method: 'POST',
      body: JSON.stringify({ username, password }),
    }),

  setFeedMode: (useMockFeed: boolean) =>
    requestJson<ConnectionStatusInfo>('/auth/feed-mode', {
      method: 'POST',
      body: JSON.stringify({ useMockFeed }),
    }),

  reconnect: () =>
    requestJson<ConnectionStatusInfo>('/auth/reconnect', {
      method: 'POST',
    }),
};
