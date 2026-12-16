using System.Collections.Concurrent;
using TradingPlatform.Api.Models;

namespace TradingPlatform.Api.Services;

public interface IPriceStore
{
    PriceTick? UpsertTick(string symbol, decimal bid, decimal ask, string? sourceTime = null, DateTime? timestampUtc = null);
    bool TryGetLatestPrice(string symbol, out PriceTick tick);
    IReadOnlyList<PriceTick> GetAllPrices();
    IReadOnlyList<PriceTick> DrainDirtyTicks();
    void Clear();
}

/// <summary>
/// Thread-safe in-memory store keeping latest market prices per symbol for fast order execution
/// and throttled UI broadcasting.
/// </summary>
public sealed class InMemoryPriceStore : IPriceStore
{
    private readonly ConcurrentDictionary<string, PriceTick> _prices = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte> _dirtySymbols = new(StringComparer.OrdinalIgnoreCase);

    public PriceTick? UpsertTick(string symbol, decimal bid, decimal ask, string? sourceTime = null, DateTime? timestampUtc = null)
    {
        if (string.IsNullOrWhiteSpace(symbol))
            return null;

        if (bid <= 0 && ask <= 0)
            return null;

        var normalizedSymbol = symbol.Trim().ToUpperInvariant();
        var effectiveBid = bid > 0 ? bid : ask;
        var effectiveAsk = ask > 0 ? ask : bid;

        if (effectiveAsk < effectiveBid)
            (effectiveBid, effectiveAsk) = (effectiveAsk, effectiveBid);

        var lastPrice = Math.Round((effectiveBid + effectiveAsk) / 2m, 6);
        var spread = Math.Round(effectiveAsk - effectiveBid, 6);
        var now = timestampUtc ?? DateTime.UtcNow;

        var updated = _prices.AddOrUpdate(
            normalizedSymbol,
            _ => new PriceTick
            {
                Symbol = normalizedSymbol,
                Bid = effectiveBid,
                Ask = effectiveAsk,
                LastPrice = lastPrice,
                Spread = spread,
                OpenPrice = lastPrice,
                High = lastPrice,
                Low = lastPrice,
                Change = 0m,
                ChangePercent = 0m,
                Direction = "flat",
                Timestamp = now,
                SourceTime = sourceTime
            },
            (_, existing) =>
            {
                // Ignore duplicate tick with identical bid/ask and source timestamp
                if (existing.Bid == effectiveBid &&
                    existing.Ask == effectiveAsk &&
                    !string.IsNullOrEmpty(sourceTime) &&
                    existing.SourceTime == sourceTime)
                {
                    return existing;
                }

                var direction = lastPrice > existing.LastPrice
                    ? "up"
                    : lastPrice < existing.LastPrice
                        ? "down"
                        : "flat";

                var open = existing.OpenPrice > 0 ? existing.OpenPrice : lastPrice;
                var change = Math.Round(lastPrice - open, 6);
                var changePct = open > 0 ? Math.Round((change / open) * 100m, 4) : 0m;

                return new PriceTick
                {
                    Symbol = normalizedSymbol,
                    Bid = effectiveBid,
                    Ask = effectiveAsk,
                    LastPrice = lastPrice,
                    Spread = spread,
                    OpenPrice = open,
                    High = Math.Max(existing.High, lastPrice),
                    Low = Math.Min(existing.Low, lastPrice),
                    Change = change,
                    ChangePercent = changePct,
                    Direction = direction,
                    Timestamp = now,
                    SourceTime = sourceTime
                };
            });

        _dirtySymbols[normalizedSymbol] = 1;
        return updated;
    }

    public bool TryGetLatestPrice(string symbol, out PriceTick tick)
    {
        if (string.IsNullOrWhiteSpace(symbol))
        {
            tick = default!;
            return false;
        }

        return _prices.TryGetValue(symbol.Trim().ToUpperInvariant(), out tick!);
    }

    public IReadOnlyList<PriceTick> GetAllPrices() =>
        _prices.Values.OrderBy(p => p.Symbol, StringComparer.OrdinalIgnoreCase).ToList();

    public IReadOnlyList<PriceTick> DrainDirtyTicks()
    {
        var keys = _dirtySymbols.Keys.ToList();
        if (keys.Count == 0)
            return Array.Empty<PriceTick>();

        var result = new List<PriceTick>(keys.Count);
        foreach (var key in keys)
        {
            if (_dirtySymbols.TryRemove(key, out _) && _prices.TryGetValue(key, out var tick))
            {
                result.Add(tick);
            }
        }

        return result;
    }

    public void Clear()
    {
        _prices.Clear();
        _dirtySymbols.Clear();
    }
}
