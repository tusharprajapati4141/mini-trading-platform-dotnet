using Microsoft.AspNetCore.Mvc;
using TradingPlatform.Api.Models.Dtos;
using TradingPlatform.Api.Services;

namespace TradingPlatform.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class PositionsController : ControllerBase
{
    private readonly ITradingService _tradingService;

    public PositionsController(ITradingService tradingService)
    {
        _tradingService = tradingService;
    }

    /// <summary>
    /// Returns open net positions and unrealized PnL calculated against live market prices.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(PositionsResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<PositionsResponse>> GetPositions(CancellationToken cancellationToken)
    {
        var result = await _tradingService.GetPositionsAsync(cancellationToken);
        return Ok(result);
    }
}
