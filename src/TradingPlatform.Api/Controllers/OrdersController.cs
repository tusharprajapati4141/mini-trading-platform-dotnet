using Microsoft.AspNetCore.Mvc;
using TradingPlatform.Api.Models.Dtos;
using TradingPlatform.Api.Services;

namespace TradingPlatform.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class OrdersController : ControllerBase
{
    private readonly ITradingService _tradingService;

    public OrdersController(ITradingService tradingService)
    {
        _tradingService = tradingService;
    }

    /// <summary>
    /// Executes a Buy/Sell market order using the latest live price in memory and persists the trade.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<OrderResponse>> PlaceOrder(
        [FromBody] PlaceOrderRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _tradingService.PlaceOrderAsync(request, cancellationToken);
        if (!result.Success)
        {
            return result.Trade is not null
                ? UnprocessableEntity(result)
                : BadRequest(result);
        }

        return Created($"/api/trades?symbol={result.Trade!.Symbol}", result);
    }
}
