using Microsoft.AspNetCore.Mvc;
using TradingPlatform.Api.Models.Dtos;
using TradingPlatform.Api.Services;

namespace TradingPlatform.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class TradesController : ControllerBase
{
    private readonly ITradingService _tradingService;

    public TradesController(ITradingService tradingService)
    {
        _tradingService = tradingService;
    }

    /// <summary>
    /// Returns persisted trade history ordered newest-first with optional filters and pagination.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(TradesPageResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<TradesPageResponse>> GetTrades(
        [FromQuery] string? symbol = null,
        [FromQuery] string? side = null,
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var result = await _tradingService.GetTradesAsync(symbol, side, status, page, pageSize, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Deletes a persisted trade record by TradeId and recalculates positions.
    /// </summary>
    [HttpDelete("{tradeId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DeleteTrade(string tradeId, CancellationToken cancellationToken)
    {
        var deleted = await _tradingService.DeleteTradeAsync(tradeId, cancellationToken);
        if (!deleted)
            return NotFound(new { message = $"Trade '{tradeId}' not found." });

        return Ok(new { deleted = tradeId });
    }
}
