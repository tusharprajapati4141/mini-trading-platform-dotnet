using Microsoft.AspNetCore.SignalR;
using TradingPlatform.Api.Hubs;
using TradingPlatform.Api.Models;
using TradingPlatform.Api.Models.Dtos;
using TradingPlatform.Api.Repositories;

namespace TradingPlatform.Api.Services;

public interface ITradingService
{
    Task<OrderResponse> PlaceOrderAsync(PlaceOrderRequest request, CancellationToken cancellationToken = default);
    Task<TradesPageResponse> GetTradesAsync(string? symbol, string? side, string? status, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<PositionsResponse> GetPositionsAsync(CancellationToken cancellationToken = default);
    Task<bool> DeleteTradeAsync(string tradeId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Handles Buy/Sell order validation, live-price execution, trade persistence,
/// position/PnL aggregation, and real-time SignalR notifications.
/// </summary>
public sealed class TradingService : ITradingService
{
    private readonly ITradeRepository _tradeRepository;
    private readonly IPriceStore _priceStore;
    private readonly IHubContext<TradingHub> _hubContext;
    private readonly ILogger<TradingService> _logger;

    public TradingService(
        ITradeRepository tradeRepository,
        IPriceStore priceStore,
        IHubContext<TradingHub> hubContext,
        ILogger<TradingService> logger)
    {
        _tradeRepository = tradeRepository;
        _priceStore = priceStore;
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task<OrderResponse> PlaceOrderAsync(PlaceOrderRequest request, CancellationToken cancellationToken = default)
    {
        var symbol = request.Symbol?.Trim().ToUpperInvariant() ?? string.Empty;
        var side = NormalizeSide(request.Side);

        if (string.IsNullOrWhiteSpace(symbol))
        {
            return new OrderResponse { Success = false, Message = "Symbol is required." };
        }

        if (side is null)
        {
            return new OrderResponse { Success = false, Message = "Side must be 'Buy' or 'Sell'." };
        }

        if (request.Quantity <= 0)
        {
            return new OrderResponse { Success = false, Message = "Quantity must be greater than zero." };
        }

        var now = DateTime.UtcNow;

        if (!_priceStore.TryGetLatestPrice(symbol, out var liveTick))
        {
            var rejectedTrade = await _tradeRepository.AddTradeAsync(new Trade
            {
                Symbol = symbol,
                Side = side,
                Quantity = request.Quantity,
                Price = 0m,
                Timestamp = now,
                Status = "Rejected",
                RejectionReason = $"No live market price available for {symbol}."
            }, cancellationToken);

            _logger.LogWarning("Order {TradeId} rejected: no live market price for {Symbol}.", rejectedTrade.TradeId, symbol);
            await SafeBroadcastTradeAsync(rejectedTrade);

            return new OrderResponse
            {
                Success = false,
                Message = rejectedTrade.RejectionReason!,
                Trade = rejectedTrade
            };
        }

        var executionPrice = side == "Buy"
            ? (liveTick.Ask > 0 ? liveTick.Ask : liveTick.LastPrice)
            : (liveTick.Bid > 0 ? liveTick.Bid : liveTick.LastPrice);

        var filledTrade = await _tradeRepository.AddTradeAsync(new Trade
        {
            Symbol = symbol,
            Side = side,
            Quantity = request.Quantity,
            Price = executionPrice,
            Timestamp = now,
            Status = "Filled"
        }, cancellationToken);

        _logger.LogInformation("Order {TradeId} filled: {Side} {Quantity} {Symbol} @ {Price}.",
            filledTrade.TradeId, filledTrade.Side, filledTrade.Quantity, filledTrade.Symbol, filledTrade.Price);

        await SafeBroadcastTradeAsync(filledTrade);

        var positions = await GetPositionsAsync(cancellationToken);
        await SafeBroadcastPositionsAsync(positions);

        return new OrderResponse
        {
            Success = true,
            Message = $"Order {filledTrade.TradeId} filled: {filledTrade.Side} {filledTrade.Quantity} {filledTrade.Symbol} @ {filledTrade.Price}",
            Trade = filledTrade
        };
    }

    public async Task<TradesPageResponse> GetTradesAsync(
        string? symbol,
        string? side,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 200);

        var (items, totalCount) = await _tradeRepository.GetTradesAsync(
            symbol, side, status, safePage, safePageSize, cancellationToken);
        var todayCount = await _tradeRepository.GetTodayTradeCountAsync(cancellationToken);

        return new TradesPageResponse
        {
            Items = items,
            TotalCount = totalCount,
            Page = safePage,
            PageSize = safePageSize,
            TotalTradesToday = todayCount
        };
    }

    public async Task<PositionsResponse> GetPositionsAsync(CancellationToken cancellationToken = default)
    {
        var filledTrades = await _tradeRepository.GetFilledTradesChronologicalAsync(cancellationToken);
        var positions = ComputePositions(filledTrades, _priceStore);

        return new PositionsResponse
        {
            Positions = positions,
            TotalUnrealizedPnl = Math.Round(positions.Sum(p => p.UnrealizedPnl), 4),
            OpenPositionsCount = positions.Count,
            ServerTime = DateTime.UtcNow
        };
    }

    public async Task<bool> DeleteTradeAsync(string tradeId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(tradeId))
            return false;

        var deleted = await _tradeRepository.DeleteTradeAsync(tradeId, cancellationToken);
        if (!deleted)
            return false;

        _logger.LogInformation("Trade {TradeId} deleted.", tradeId);
        try
        {
            await _hubContext.Clients.All.SendAsync("ReceiveTradeDeleted", tradeId, cancellationToken);
            var positions = await GetPositionsAsync(cancellationToken);
            await SafeBroadcastPositionsAsync(positions);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to broadcast trade deletion for {TradeId}.", tradeId);
        }

        return true;
    }

    public static IReadOnlyList<PositionSummary> ComputePositions(
        IEnumerable<Trade> filledTrades,
        IPriceStore priceStore)
    {
        var trackers = new Dictionary<string, (decimal NetQty, decimal AvgPrice, int Count)>(StringComparer.OrdinalIgnoreCase);

        foreach (var trade in filledTrades)
        {
            if (!string.Equals(trade.Status, "Filled", StringComparison.OrdinalIgnoreCase))
                continue;

            var signedQty = string.Equals(trade.Side, "Buy", StringComparison.OrdinalIgnoreCase)
                ? trade.Quantity
                : -trade.Quantity;

            trackers.TryGetValue(trade.Symbol, out var current);
            var (netQty, avgPrice, count) = current;
            count++;

            if (netQty == 0m)
            {
                netQty = signedQty;
                avgPrice = trade.Price;
            }
            else if (Math.Sign(netQty) == Math.Sign(signedQty))
            {
                var totalAbs = Math.Abs(netQty) + Math.Abs(signedQty);
                avgPrice = totalAbs > 0
                    ? ((Math.Abs(netQty) * avgPrice) + (Math.Abs(signedQty) * trade.Price)) / totalAbs
                    : trade.Price;
                netQty += signedQty;
            }
            else
            {
                var nextQty = netQty + signedQty;
                if (nextQty == 0m)
                {
                    netQty = 0m;
                    avgPrice = 0m;
                }
                else if (Math.Sign(nextQty) != Math.Sign(netQty))
                {
                    // Position flipped side
                    netQty = nextQty;
                    avgPrice = trade.Price;
                }
                else
                {
                    // Partial close keeps existing average entry price
                    netQty = nextQty;
                }
            }

            trackers[trade.Symbol] = (netQty, avgPrice, count);
        }

        var summaries = new List<PositionSummary>();
        foreach (var (symbol, state) in trackers.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (state.NetQty == 0m)
                continue;

            var hasLive = priceStore.TryGetLatestPrice(symbol, out var tick);
            var markPrice = hasLive
                ? (state.NetQty > 0 ? tick.Bid : tick.Ask)
                : state.AvgPrice;

            if (markPrice <= 0)
                markPrice = state.AvgPrice;

            var pnl = Math.Round((markPrice - state.AvgPrice) * state.NetQty, 4);
            var notional = Math.Abs(state.NetQty) * state.AvgPrice;
            var pnlPct = notional > 0 ? Math.Round((pnl / notional) * 100m, 4) : 0m;

            summaries.Add(new PositionSummary
            {
                Symbol = symbol,
                NetPosition = state.NetQty,
                Side = state.NetQty > 0 ? "Long" : "Short",
                AvgEntryPrice = Math.Round(state.AvgPrice, 6),
                CurrentPrice = Math.Round(markPrice, 6),
                UnrealizedPnl = pnl,
                UnrealizedPnlPercent = pnlPct,
                TradeCount = state.Count
            });
        }

        return summaries;
    }

    private static string? NormalizeSide(string? side)
    {
        if (string.Equals(side?.Trim(), "Buy", StringComparison.OrdinalIgnoreCase))
            return "Buy";
        if (string.Equals(side?.Trim(), "Sell", StringComparison.OrdinalIgnoreCase))
            return "Sell";
        return null;
    }

    private async Task SafeBroadcastTradeAsync(Trade trade)
    {
        try
        {
            await _hubContext.Clients.All.SendAsync("ReceiveTradeExecuted", trade);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to broadcast trade {TradeId} to SignalR clients.", trade.TradeId);
        }
    }

    private async Task SafeBroadcastPositionsAsync(PositionsResponse positions)
    {
        try
        {
            await _hubContext.Clients.All.SendAsync("ReceivePositions", positions);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to broadcast positions to SignalR clients.");
        }
    }
}
