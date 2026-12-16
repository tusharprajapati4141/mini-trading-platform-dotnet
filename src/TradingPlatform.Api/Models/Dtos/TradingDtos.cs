using System.ComponentModel.DataAnnotations;
using TradingPlatform.Api.Models;

namespace TradingPlatform.Api.Models.Dtos;

public sealed class PlaceOrderRequest
{
    [Required]
    [MaxLength(32)]
    public string Symbol { get; set; } = string.Empty;

    [Required]
    [MaxLength(8)]
    public string Side { get; set; } = string.Empty;

    [Range(0.000001, 100000000)]
    public decimal Quantity { get; set; }
}

public sealed class OrderResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public Trade? Trade { get; set; }
}

public sealed class TradesPageResponse
{
    public IReadOnlyList<Trade> Items { get; set; } = Array.Empty<Trade>();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalTradesToday { get; set; }
}

public sealed class PositionsResponse
{
    public IReadOnlyList<PositionSummary> Positions { get; set; } = Array.Empty<PositionSummary>();
    public decimal TotalUnrealizedPnl { get; set; }
    public int OpenPositionsCount { get; set; }
    public DateTime ServerTime { get; set; } = DateTime.UtcNow;
}

public sealed class ConnectCredentialsRequest
{
    [Required]
    public string Username { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}

public sealed class SymbolSubscriptionRequest
{
    [Required]
    [MinLength(1)]
    public List<string> Symbols { get; set; } = new();
}

public sealed class FeedModeRequest
{
    public bool UseMockFeed { get; set; }
}
