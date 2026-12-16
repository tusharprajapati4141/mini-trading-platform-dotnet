using Microsoft.AspNetCore.Mvc;
using TradingPlatform.Api.Models;
using TradingPlatform.Api.Models.Dtos;
using TradingPlatform.Api.Services;

namespace TradingPlatform.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController : ControllerBase
{
    private readonly IActTraderAuthService _authService;
    private readonly IActTraderWebSocketService _wsService;

    public AuthController(IActTraderAuthService authService, IActTraderWebSocketService wsService)
    {
        _authService = authService;
        _wsService = wsService;
    }

    [HttpGet("status")]
    [ProducesResponseType(typeof(ConnectionStatusInfo), StatusCodes.Status200OK)]
    public ActionResult<ConnectionStatusInfo> GetStatus()
    {
        return Ok(_wsService.GetStatus());
    }

    /// <summary>
    /// Updates ActTrader demo credentials in backend memory for this session and connects to the live feed.
    /// </summary>
    [HttpPost("connect")]
    [ProducesResponseType(typeof(ConnectionStatusInfo), StatusCodes.Status200OK)]
    public async Task<ActionResult<ConnectionStatusInfo>> Connect([FromBody] ConnectCredentialsRequest request)
    {
        _authService.UpdateCredentials(request.Username, request.Password);
        await _wsService.SetFeedModeAsync(useMockFeed: false);
        return Ok(_wsService.GetStatus());
    }

    /// <summary>
    /// Switches between Simulated Demo Feed and Live ActTrader Feed without restarting.
    /// </summary>
    [HttpPost("feed-mode")]
    [ProducesResponseType(typeof(ConnectionStatusInfo), StatusCodes.Status200OK)]
    public async Task<ActionResult<ConnectionStatusInfo>> SetFeedMode([FromBody] FeedModeRequest request)
    {
        await _wsService.SetFeedModeAsync(request.UseMockFeed);
        return Ok(_wsService.GetStatus());
    }

    /// <summary>
    /// Forces token refresh and WebSocket reconnection.
    /// </summary>
    [HttpPost("reconnect")]
    [ProducesResponseType(typeof(ConnectionStatusInfo), StatusCodes.Status200OK)]
    public async Task<ActionResult<ConnectionStatusInfo>> Reconnect()
    {
        await _wsService.TriggerReconnectAsync();
        return Ok(_wsService.GetStatus());
    }
}
