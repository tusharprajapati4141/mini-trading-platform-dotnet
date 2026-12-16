using Microsoft.AspNetCore.SignalR;
using TradingPlatform.Api.Hubs;
using TradingPlatform.Api.Models;

namespace TradingPlatform.Api.Hubs;

/// <summary>
/// SignalR hub pushing real-time throttled price batches, connection state changes,
/// trade confirmations, and updated positions to connected clients without page refresh.
/// </summary>
public sealed class TradingHub : Hub
{
    public const string HubRoute = "/hubs/trading";

    private readonly Services.IPriceStore _priceStore;
    private readonly Services.IActTraderWebSocketService _wsService;

    public TradingHub(
        Services.IPriceStore priceStore,
        Services.IActTraderWebSocketService wsService)
    {
        _priceStore = priceStore;
        _wsService = wsService;
    }

    public override async Task OnConnectedAsync()
    {
        await Clients.Caller.SendAsync("ReceiveConnectionStatus", _wsService.GetStatus());
        var snapshot = _priceStore.GetAllPrices();
        if (snapshot.Count > 0)
        {
            await Clients.Caller.SendAsync("ReceivePrices", snapshot);
        }

        await base.OnConnectedAsync();
    }
}
