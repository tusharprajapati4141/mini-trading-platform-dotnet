using TradingPlatform.Api.Models;

namespace TradingPlatform.Api.Repositories;

public interface ITradeRepository
{
    Task<Trade> AddTradeAsync(Trade trade, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Trade> Items, int TotalCount)> GetTradesAsync(
        string? symbol,
        string? side,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Trade>> GetFilledTradesChronologicalAsync(CancellationToken cancellationToken = default);
    Task<int> GetTodayTradeCountAsync(CancellationToken cancellationToken = default);
    Task<bool> DeleteTradeAsync(string tradeId, CancellationToken cancellationToken = default);
}
