using Microsoft.EntityFrameworkCore;
using TradingPlatform.Api.Data;
using TradingPlatform.Api.Models;

namespace TradingPlatform.Api.Repositories;

public sealed class TradeRepository : ITradeRepository
{
    private const int TradeIdStart = 10001;
    private static readonly SemaphoreSlim IdLock = new(1, 1);
    private readonly TradingDbContext _db;

    public TradeRepository(TradingDbContext db)
    {
        _db = db;
    }

    public async Task<Trade> AddTradeAsync(Trade trade, CancellationToken cancellationToken = default)
    {
        await IdLock.WaitAsync(cancellationToken);
        try
        {
            if (string.IsNullOrWhiteSpace(trade.TradeId))
            {
                var maxId = await _db.Trades.MaxAsync(t => (int?)t.Id, cancellationToken) ?? 0;
                trade.TradeId = $"TRD{TradeIdStart + maxId}";
            }

            _db.Trades.Add(trade);
            await _db.SaveChangesAsync(cancellationToken);
            return trade;
        }
        finally
        {
            IdLock.Release();
        }
    }

    public async Task<(IReadOnlyList<Trade> Items, int TotalCount)> GetTradesAsync(
        string? symbol,
        string? side,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Trades.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(symbol))
        {
            var normalizedSymbol = symbol.Trim().ToUpperInvariant();
            query = query.Where(t => t.Symbol == normalizedSymbol);
        }

        if (!string.IsNullOrWhiteSpace(side))
        {
            var normalizedSide = side.Trim();
            query = query.Where(t => t.Side == normalizedSide);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalizedStatus = status.Trim();
            query = query.Where(t => t.Status == normalizedStatus);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(t => t.Timestamp)
            .ThenByDescending(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<Trade>> GetFilledTradesChronologicalAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Trades
            .AsNoTracking()
            .Where(t => t.Status == "Filled")
            .OrderBy(t => t.Timestamp)
            .ThenBy(t => t.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> GetTodayTradeCountAsync(CancellationToken cancellationToken = default)
    {
        var utcToday = DateTime.UtcNow.Date;
        return await _db.Trades
            .AsNoTracking()
            .CountAsync(t => t.Timestamp >= utcToday, cancellationToken);
    }

    public async Task<bool> DeleteTradeAsync(string tradeId, CancellationToken cancellationToken = default)
    {
        var normalized = tradeId.Trim();
        var existing = await _db.Trades.FirstOrDefaultAsync(t => t.TradeId == normalized, cancellationToken);
        if (existing is null)
            return false;

        _db.Trades.Remove(existing);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
