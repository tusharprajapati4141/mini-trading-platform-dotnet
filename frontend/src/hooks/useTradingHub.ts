import { useCallback, useEffect, useRef, useState } from 'react';
import * as signalR from '@microsoft/signalr';
import { tradingApi } from '../services/api';
import type {
  ConnectionStatusInfo,
  PositionsResponse,
  PriceTick,
  Trade,
} from '../types/trading';

export type FlashMap = Record<string, 'up' | 'down' | null>;

export function useTradingHub() {
  const [connectionStatus, setConnectionStatus] = useState<ConnectionStatusInfo>({
    state: 'Connecting',
    feedMode: 'Simulated',
    message: 'Connecting to backend...',
    isAuthenticated: false,
    hasCredentials: false,
    subscribedSymbols: ['BTC-USD', 'GBPUSD', 'USDJPY', 'EURUSD', 'XAUUSD', 'USOIL'],
    reconnectAttempts: 0,
    serverTime: new Date().toISOString(),
  });
  const [pricesMap, setPricesMap] = useState<Record<string, PriceTick>>({});
  const [flashMap, setFlashMap] = useState<FlashMap>({});
  const [latestTrade, setLatestTrade] = useState<Trade | null>(null);
  const [deletedTradeSignal, setDeletedTradeSignal] = useState<number>(0);
  const [positions, setPositions] = useState<PositionsResponse>({
    positions: [],
    totalUnrealizedPnl: 0,
    openPositionsCount: 0,
    serverTime: new Date().toISOString(),
  });
  const [signalrConnected, setSignalrConnected] = useState(false);

  const flashTimers = useRef<Record<string, number>>({});

  const applyPriceBatch = useCallback((ticks: PriceTick[]) => {
    if (!ticks || ticks.length === 0) return;

    setPricesMap((prev) => {
      const next = { ...prev };
      for (const tick of ticks) {
        next[tick.symbol] = tick;
      }
      return next;
    });

    const newFlashes: Record<string, 'up' | 'down'> = {};
    for (const tick of ticks) {
      if (tick.direction === 'up' || tick.direction === 'down') {
        newFlashes[tick.symbol] = tick.direction;
        if (flashTimers.current[tick.symbol]) {
          window.clearTimeout(flashTimers.current[tick.symbol]);
        }
        flashTimers.current[tick.symbol] = window.setTimeout(() => {
          setFlashMap((prev) => ({ ...prev, [tick.symbol]: null }));
        }, 450);
      }
    }

    if (Object.keys(newFlashes).length > 0) {
      setFlashMap((prev) => ({ ...prev, ...newFlashes }));
    }
  }, []);

  const refreshInitialData = useCallback(async () => {
    try {
      const [health, initialPrices, initialPositions] = await Promise.all([
        tradingApi.getHealth(),
        tradingApi.getPrices(),
        tradingApi.getPositions(),
      ]);
      setConnectionStatus(health.connection);
      applyPriceBatch(initialPrices);
      setPositions(initialPositions);
    } catch (err) {
      setConnectionStatus((prev) => ({
        ...prev,
        state: 'Error',
        message: err instanceof Error ? err.message : 'Unable to reach trading backend',
      }));
    }
  }, [applyPriceBatch]);

  useEffect(() => {
    void refreshInitialData();

    const hub = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/trading')
      .withAutomaticReconnect([0, 1500, 3000, 5000, 10000])
      .configureLogging(signalR.LogLevel.Warning)
      .build();

    hub.on('ReceiveConnectionStatus', (status: ConnectionStatusInfo) => {
      setConnectionStatus(status);
    });

    hub.on('ReceivePrices', (batch: PriceTick[]) => {
      applyPriceBatch(batch);
    });

    hub.on('ReceiveTradeExecuted', (trade: Trade) => {
      setLatestTrade(trade);
    });

    hub.on('ReceiveTradeDeleted', (_tradeId: string) => {
      setDeletedTradeSignal((n) => n + 1);
    });

    hub.on('ReceivePositions', (pos: PositionsResponse) => {
      setPositions(pos);
    });

    hub.onreconnecting(() => {
      setSignalrConnected(false);
    });

    hub.onreconnected(() => {
      setSignalrConnected(true);
      void refreshInitialData();
    });

    hub.onclose(() => {
      setSignalrConnected(false);
    });

    hub
      .start()
      .then(() => setSignalrConnected(true))
      .catch(() => setSignalrConnected(false));

    return () => {
      Object.values(flashTimers.current).forEach((id) => window.clearTimeout(id));
      void hub.stop();
    };
  }, [applyPriceBatch, refreshInitialData]);

  // Recompute live unrealized PnL smoothly in UI as prices tick
  const livePositions: PositionsResponse = {
    ...positions,
    positions: positions.positions.map((pos) => {
      const tick = pricesMap[pos.symbol];
      if (!tick) return pos;
      const mark = pos.netPosition > 0 ? tick.bid : tick.ask;
      if (mark <= 0) return pos;
      const pnl = Number(((mark - pos.avgEntryPrice) * pos.netPosition).toFixed(4));
      const notional = Math.abs(pos.netPosition) * pos.avgEntryPrice;
      const pnlPct = notional > 0 ? Number(((pnl / notional) * 100).toFixed(4)) : 0;
      return {
        ...pos,
        currentPrice: mark,
        unrealizedPnl: pnl,
        unrealizedPnlPercent: pnlPct,
      };
    }),
  };

  livePositions.totalUnrealizedPnl = Number(
    livePositions.positions.reduce((acc, p) => acc + p.unrealizedPnl, 0).toFixed(4)
  );

  return {
    connectionStatus,
    setConnectionStatus,
    prices: Object.values(pricesMap).sort((a, b) => a.symbol.localeCompare(b.symbol)),
    pricesMap,
    flashMap,
    latestTrade,
    deletedTradeSignal,
    positions: livePositions,
    signalrConnected,
    refreshPositions: async () => {
      const latest = await tradingApi.getPositions();
      setPositions(latest);
    },
  };
}
