using Microsoft.EntityFrameworkCore;
using TradingPlatform.Api.Configuration;
using TradingPlatform.Api.Data;
using TradingPlatform.Api.Hubs;
using TradingPlatform.Api.Repositories;
using TradingPlatform.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ActTraderOptions>(options =>
{
    builder.Configuration.GetSection(ActTraderOptions.SectionName).Bind(options);

    // Allow standard flat environment variables in addition to ActTrader__Username / ActTrader__Password
    var envUser = Environment.GetEnvironmentVariable("ACTTRADER_USERNAME")
                  ?? Environment.GetEnvironmentVariable("TRADING_USERNAME");
    var envPass = Environment.GetEnvironmentVariable("ACTTRADER_PASSWORD")
                  ?? Environment.GetEnvironmentVariable("TRADING_PASSWORD");
    var envAuthUrl = Environment.GetEnvironmentVariable("ACTTRADER_AUTH_URL");
    var envWsUrl = Environment.GetEnvironmentVariable("ACTTRADER_WS_URL");
    var envUseMock = Environment.GetEnvironmentVariable("USE_MOCK_FEED")
                     ?? Environment.GetEnvironmentVariable("ACTTRADER_USE_MOCK_FEED");

    if (!string.IsNullOrWhiteSpace(envUser)) options.Username = envUser;
    if (!string.IsNullOrWhiteSpace(envPass)) options.Password = envPass;
    if (!string.IsNullOrWhiteSpace(envAuthUrl)) options.AuthEndpoint = envAuthUrl;
    if (!string.IsNullOrWhiteSpace(envWsUrl)) options.WebSocketEndpoint = envWsUrl;
    if (!string.IsNullOrWhiteSpace(envUseMock) && bool.TryParse(envUseMock, out var parsedMock))
    {
        options.UseMockFeed = parsedMock;
    }
    else if (!string.IsNullOrWhiteSpace(envUser) && !string.IsNullOrWhiteSpace(envPass) &&
             string.IsNullOrWhiteSpace(envUseMock))
    {
        // When user explicitly exports credentials without USE_MOCK_FEED, try Live ActTrader first
        // (and auto-fallback cleanly if broker returns 401 access_denied).
        options.UseMockFeed = false;
    }
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                       ?? "Data Source=trading.db";

builder.Services.AddDbContext<TradingDbContext>(options =>
    options.UseSqlite(connectionString));

builder.Services.AddHttpClient("ActTraderAuth", client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("MiniTradingPlatform/1.0");
});

builder.Services.AddSingleton<IPriceStore, InMemoryPriceStore>();
builder.Services.AddSingleton<IActTraderAuthService, ActTraderAuthService>();
builder.Services.AddSingleton<ActTraderWebSocketService>();
builder.Services.AddSingleton<IActTraderWebSocketService>(sp => sp.GetRequiredService<ActTraderWebSocketService>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<ActTraderWebSocketService>());

builder.Services.AddScoped<ITradeRepository, TradeRepository>();
builder.Services.AddScoped<ITradingService, TradingService>();

builder.Services.AddSignalR();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "Mini Trading Platform API",
        Version = "v1",
        Description = "Real-time ActTrader REST/WebSocket integration, SignalR price streaming, order execution, and SQLite trade storage."
    });
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.WithOrigins("http://localhost:5173", "http://127.0.0.1:5173", "http://localhost:3000")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TradingDbContext>();
    db.Database.EnsureCreated();
}

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors("FrontendPolicy");
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthorization();

app.MapControllers();
app.MapHub<TradingHub>(TradingHub.HubRoute);
app.MapFallbackToFile("index.html");

app.Run();
