using Microsoft.AspNetCore.Mvc;
using TradingPlatform.Api.Models;
using TradingPlatform.Api.Services;

namespace TradingPlatform.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class HealthController : ControllerBase
{
    private readonly IActTraderWebSocketService _wsService;
    private readonly IPriceStore _priceStore;

    public HealthController(IActTraderWebSocketService wsService, IPriceStore priceStore)
    {
        _wsService = wsService;
        _priceStore = priceStore;
    }

    /// <summary>
    /// Returns backend health, ActTrader auth/WebSocket status, and active price count.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public ActionResult GetHealth()
    {
        var status = _wsService.GetStatus();
        var pricesCount = _priceStore.GetAllPrices().Count;

        return Ok(new
        {
            status = "Healthy",
            connection = status,
            liveSymbolsCount = pricesCount,
            serverTime = DateTime.UtcNow
        });
    }
}
