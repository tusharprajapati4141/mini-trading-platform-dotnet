export type ConnectionStateName = 'Connected' | 'Connecting' | 'Disconnected' | 'Error';

export interface ConnectionStatusInfo {
  state: ConnectionStateName;
  feedMode: 'Live' | 'Simulated' | 'SimulatedFallback' | string;
  message: string;
  isAuthenticated: boolean;
  hasCredentials: boolean;
  tokenExpiresAt?: string | null;
  subscribedSymbols: string[];
  lastMessageAt?: string | null;
  reconnectAttempts: number;
  serverTime: string;
}

export interface PriceTick {
  symbol: string;
  bid: number;
  ask: number;
  lastPrice: number;
  spread: number;
  openPrice: number;
  high: number;
  low: number;
  change: number;
  changePercent: number;
  direction: 'up' | 'down' | 'flat';
  timestamp: string;
  sourceTime?: string | null;
}

export interface Trade {
  id: number;
  tradeId: string;
  symbol: string;
  side: 'Buy' | 'Sell';
  quantity: number;
  price: number;
  timestamp: string;
  status: 'Filled' | 'Rejected';
  rejectionReason?: string | null;
}

export interface TradesPageResponse {
  items: Trade[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalTradesToday: number;
}

export interface OrderResponse {
  success: boolean;
  message: string;
  trade?: Trade | null;
}

export interface PositionSummary {
  symbol: string;
  netPosition: number;
  side: 'Long' | 'Short' | 'Flat';
  avgEntryPrice: number;
  currentPrice: number;
  unrealizedPnl: number;
  unrealizedPnlPercent: number;
  tradeCount: number;
}

export interface PositionsResponse {
  positions: PositionSummary[];
  totalUnrealizedPnl: number;
  openPositionsCount: number;
  serverTime: string;
}
