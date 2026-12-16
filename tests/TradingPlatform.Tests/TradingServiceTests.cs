using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TradingPlatform.Api.Data;
using TradingPlatform.Api.Hubs;
using TradingPlatform.Api.Models.Dtos;
using TradingPlatform.Api.Repositories;
using TradingPlatform.Api.Services;

namespace TradingPlatform.Tests;

public sealed class TradingServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly TradingDbContext _db;
    private readonly InMemoryPriceStore _priceStore;
    private readonly TradingService _service;

    public TradingServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<TradingDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new TradingDbContext(options);
        _db.Database.EnsureCreated();

        _priceStore = new InMemoryPriceStore();
        var repo = new TradeRepository(_db);
        _service = new TradingService(repo, _priceStore, new NoOpHubContext(), NullLogger<TradingService>.Instance);
    }

    [Fact]
    public async Task PlaceOrderAsync_BuyAndSell_UsesLiveAskAndBidAndComputesPositions()
    {
        _priceStore.UpsertTick("EURUSD", 1.08340m, 1.08360m, "t1");

        var buyResult = await _service.PlaceOrderAsync(new PlaceOrderRequest
        {
            Symbol = "eurusd",
            Side = "Buy",
            Quantity = 2.0m
        });

        Assert.True(buyResult.Success);
        Assert.NotNull(buyResult.Trade);
        Assert.Equal("TRD10001", buyResult.Trade!.TradeId);
        Assert.Equal("Filled", buyResult.Trade.Status);
        Assert.Equal(1.08360m, buyResult.Trade.Price); // Ask for Buy

        // Market moves up
        _priceStore.UpsertTick("EURUSD", 1.08500m, 1.08520m, "t2");

        var positions = await _service.GetPositionsAsync();
        Assert.Single(positions.Positions);
        var pos = positions.Positions[0];
        Assert.Equal("Long", pos.Side);
        Assert.Equal(2.0m, pos.NetPosition);
        Assert.Equal(1.08360m, pos.AvgEntryPrice);
        Assert.Equal(1.08500m, pos.CurrentPrice); // Marked at Bid for Long
        Assert.Equal(0.0028m, pos.UnrealizedPnl);

        // Partial close via Sell at live Bid
        var sellResult = await _service.PlaceOrderAsync(new PlaceOrderRequest
        {
            Symbol = "EURUSD",
            Side = "Sell",
            Quantity = 1.0m
        });

        Assert.True(sellResult.Success);
        Assert.Equal("TRD10002", sellResult.Trade!.TradeId);
        Assert.Equal(1.08500m, sellResult.Trade.Price); // Bid for Sell
    }

    [Fact]
    public async Task PlaceOrderAsync_NoLivePrice_RecordsRejectedTrade()
    {
        var result = await _service.PlaceOrderAsync(new PlaceOrderRequest
        {
            Symbol = "XAUUSD",
            Side = "Buy",
            Quantity = 1.0m
        });

        Assert.False(result.Success);
        Assert.NotNull(result.Trade);
        Assert.Equal("Rejected", result.Trade!.Status);
        Assert.Equal(0m, result.Trade.Price);
    }

    [Fact]
    public async Task PlaceOrderAsync_NonPositiveQuantity_ReturnsFailureWithoutSaving()
    {
        _priceStore.UpsertTick("BTC-USD", 67000m, 67050m, "t1");

        var result = await _service.PlaceOrderAsync(new PlaceOrderRequest
        {
            Symbol = "BTC-USD",
            Side = "Buy",
            Quantity = 0m
        });

        Assert.False(result.Success);
        Assert.Null(result.Trade);
        Assert.Equal(0, await _db.Trades.CountAsync());
    }

    [Fact]
    public async Task DeleteTradeAsync_ExistingTrade_RemovesTradeAndRecalculatesPositions()
    {
        _priceStore.UpsertTick("USOIL", 77.30m, 77.40m, "t1");
        var order = await _service.PlaceOrderAsync(new PlaceOrderRequest
        {
            Symbol = "USOIL",
            Side = "Buy",
            Quantity = 1.5m
        });

        Assert.True(order.Success);
        var deleted = await _service.DeleteTradeAsync(order.Trade!.TradeId);
        Assert.True(deleted);
        Assert.Equal(0, await _db.Trades.CountAsync());
        var positions = await _service.GetPositionsAsync();
        Assert.Empty(positions.Positions);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private sealed class NoOpHubContext : IHubContext<TradingHub>
    {
        public IHubClients Clients { get; } = new NoOpHubClients();
        public IGroupManager Groups => throw new NotSupportedException();

        private sealed class NoOpHubClients : IHubClients
        {
            private static readonly IClientProxy Proxy = new NoOpClientProxy();
            public IClientProxy All => Proxy;
            public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => Proxy;
            public IClientProxy Client(string connectionId) => Proxy;
            public IClientProxy Clients(IReadOnlyList<string> connectionIds) => Proxy;
            public IClientProxy Group(string groupName) => Proxy;
            public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => Proxy;
            public IClientProxy Groups(IReadOnlyList<string> groupNames) => Proxy;
            public IClientProxy User(string userId) => Proxy;
            public IClientProxy Users(IReadOnlyList<string> userIds) => Proxy;
        }

        private sealed class NoOpClientProxy : IClientProxy
        {
            public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default) =>
                Task.CompletedTask;
        }
    }
}
