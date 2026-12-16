using Microsoft.AspNetCore.Mvc;
using TradingPlatform.Api.Models;
using TradingPlatform.Api.Models.Dtos;
using TradingPlatform.Api.Services;

namespace TradingPlatform.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class PricesController : ControllerBase
{
    private readonly IPriceStore _priceStore;
    private readonly IActTraderWebSocketService _wsService;

    public PricesController(IPriceStore priceStore, IActTraderWebSocketService wsService)
    {
        _priceStore = priceStore;
        _wsService = wsService;
    }

    /// <summary>
    /// Returns the latest in-memory market price snapshot per subscribed instrument.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<PriceTick>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<PriceTick>> GetPrices()
    {
        return Ok(_priceStore.GetAllPrices());
    }

    /// <summary>
    /// Subscribes to additional ActTrader instruments on the active WebSocket stream.
    /// </summary>
    [HttpPost("subscribe")]
    [ProducesResponseType(typeof(ConnectionStatusInfo), StatusCodes.Status200OK)]
    public async Task<ActionResult<ConnectionStatusInfo>> Subscribe(
        [FromBody] SymbolSubscriptionRequest request,
        CancellationToken cancellationToken)
    {
        await _wsService.SubscribeAsync(request.Symbols, cancellationToken);
        return Ok(_wsService.GetStatus());
    }

    /// <summary>
    /// Unsubscribes from instruments on the active WebSocket stream.
    /// </summary>
    [HttpPost("unsubscribe")]
    [ProducesResponseType(typeof(ConnectionStatusInfo), StatusCodes.Status200OK)]
    public async Task<ActionResult<ConnectionStatusInfo>> Unsubscribe(
        [FromBody] SymbolSubscriptionRequest request,
        CancellationToken cancellationToken)
    {
        await _wsService.UnsubscribeAsync(request.Symbols, cancellationToken);
        return Ok(_wsService.GetStatus());
    }
}
