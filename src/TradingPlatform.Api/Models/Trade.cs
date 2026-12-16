using System.ComponentModel.DataAnnotations;

namespace TradingPlatform.Api.Models;

/// <summary>
/// Persisted trade execution record matching assignment storage requirements.
/// </summary>
public sealed class Trade
{
    public int Id { get; set; }

    [Required]
    [MaxLength(32)]
    public string TradeId { get; set; } = string.Empty;

    [Required]
    [MaxLength(32)]
    public string Symbol { get; set; } = string.Empty;

    [Required]
    [MaxLength(8)]
    public string Side { get; set; } = string.Empty; // Buy | Sell

    public decimal Quantity { get; set; }

    public decimal Price { get; set; }

    public DateTime Timestamp { get; set; }

    [Required]
    [MaxLength(16)]
    public string Status { get; set; } = "Filled"; // Filled | Rejected

    [MaxLength(256)]
    public string? RejectionReason { get; set; }
}
