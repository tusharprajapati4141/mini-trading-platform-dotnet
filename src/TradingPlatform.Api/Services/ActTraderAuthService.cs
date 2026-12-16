using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TradingPlatform.Api.Configuration;

namespace TradingPlatform.Api.Services;

public interface IActTraderAuthService
{
    bool HasCredentials { get; }
    bool IsAuthenticated { get; }
    DateTime? TokenExpiresAt { get; }
    void UpdateCredentials(string username, string password);
    void InvalidateToken();
    Task<string> GetTokenAsync(bool forceRefresh = false, CancellationToken cancellationToken = default);
}

public sealed class ActTraderAuthService : IActTraderAuthService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptions<ActTraderOptions> _options;
    private readonly ILogger<ActTraderAuthService> _logger;
    private readonly SemaphoreSlim _authLock = new(1, 1);

    private string? _username;
    private string? _password;
    private string? _cachedToken;
    private DateTime? _tokenExpiresAt;

    public ActTraderAuthService(
        IHttpClientFactory httpClientFactory,
        IOptions<ActTraderOptions> options,
        ILogger<ActTraderAuthService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options;
        _logger = logger;

        _username = options.Value.Username;
        _password = options.Value.Password;
    }

    public bool HasCredentials =>
        !string.IsNullOrWhiteSpace(_username) && !string.IsNullOrWhiteSpace(_password);

    public bool IsAuthenticated =>
        !string.IsNullOrEmpty(_cachedToken) &&
        _tokenExpiresAt.HasValue &&
        DateTime.UtcNow < _tokenExpiresAt.Value;

    public DateTime? TokenExpiresAt => _tokenExpiresAt;

    public void UpdateCredentials(string username, string password)
    {
        _authLock.Wait();
        try
        {
            _username = username.Trim();
            _password = password;
            _cachedToken = null;
            _tokenExpiresAt = null;
            _logger.LogInformation("ActTrader runtime credentials updated in memory for user {Username}.", _username);
        }
        finally
        {
            _authLock.Release();
        }
    }

    public void InvalidateToken()
    {
        _cachedToken = null;
        _tokenExpiresAt = null;
    }

    public async Task<string> GetTokenAsync(bool forceRefresh = false, CancellationToken cancellationToken = default)
    {
        await _authLock.WaitAsync(cancellationToken);
        try
        {
            if (!forceRefresh &&
                !string.IsNullOrEmpty(_cachedToken) &&
                _tokenExpiresAt.HasValue &&
                DateTime.UtcNow < _tokenExpiresAt.Value.AddMinutes(-1))
            {
                return _cachedToken;
            }

            if (!HasCredentials)
            {
                throw new InvalidOperationException(
                    "ActTrader credentials are not configured. Set ACTTRADER_USERNAME / ACTTRADER_PASSWORD environment variables or enter demo credentials in the Connection Settings dialog.");
            }

            var lifetime = Math.Max(1, _options.Value.TokenLifetimeMinutes);
            var authUri = BuildAuthUri(_options.Value.AuthEndpoint, lifetime);
            var client = _httpClientFactory.CreateClient("ActTraderAuth");

            _logger.LogInformation("Requesting ActTrader session token from {AuthEndpoint} (lifetime={Lifetime}m).",
                _options.Value.AuthEndpoint, lifetime);

            using var initialResponse = await client.GetAsync(authUri, cancellationToken);
            HttpResponseMessage finalResponse;

            if (initialResponse.StatusCode == HttpStatusCode.Unauthorized)
            {
                var wwwAuth = initialResponse.Headers.WwwAuthenticate.FirstOrDefault()?.ToString()
                              ?? (initialResponse.Headers.TryGetValues("WWW-Authenticate", out var rawValues)
                                  ? rawValues.FirstOrDefault()
                                  : null);

                if (string.IsNullOrWhiteSpace(wwwAuth))
                {
                    throw new HttpRequestException("ActTrader auth returned 401 Unauthorized without WWW-Authenticate challenge header.");
                }

                string authorizationHeader;
                if (DigestAuthHelper.IsDigestChallenge(wwwAuth))
                {
                    var challenge = DigestAuthHelper.ParseDigestChallenge(wwwAuth)
                                    ?? throw new InvalidOperationException($"Failed to parse Digest challenge header: {wwwAuth}");
                    authorizationHeader = DigestAuthHelper.BuildDigestHeader(
                        challenge, _username!, _password!, "GET", authUri.PathAndQuery);
                    _logger.LogDebug("Responding to ActTrader HTTP Digest challenge (realm={Realm}, algorithm={Algorithm}).",
                        challenge.Realm, challenge.Algorithm);
                }
                else if (DigestAuthHelper.IsBasicChallenge(wwwAuth))
                {
                    authorizationHeader = DigestAuthHelper.BuildBasicHeader(_username!, _password!);
                    _logger.LogDebug("Responding to ActTrader HTTP Basic challenge.");
                }
                else
                {
                    throw new InvalidOperationException($"Unsupported WWW-Authenticate scheme returned by ActTrader: {wwwAuth}");
                }

                using var authRequest = new HttpRequestMessage(HttpMethod.Get, authUri);
                authRequest.Headers.TryAddWithoutValidation("Authorization", authorizationHeader);
                authRequest.Headers.TryAddWithoutValidation("User-Agent", "MiniTradingPlatform/1.0");
                authRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                finalResponse = await client.SendAsync(authRequest, cancellationToken);
            }
            else
            {
                finalResponse = initialResponse;
            }

            using (finalResponse)
            {
                var body = await finalResponse.Content.ReadAsStringAsync(cancellationToken);
                if (!finalResponse.IsSuccessStatusCode)
                {
                    _logger.LogWarning("ActTrader auth failed with status {StatusCode}: {Body}",
                        (int)finalResponse.StatusCode, TruncateForLog(body));
                    var detail = ExtractErrorMessage(body);
                    var suffix = string.IsNullOrWhiteSpace(detail) ? finalResponse.ReasonPhrase : detail;
                    throw new HttpRequestException(
                        $"ActTrader authentication failed (HTTP {(int)finalResponse.StatusCode}: {suffix}). Verify your ActTrader demo credentials or API access.",
                        inner: null,
                        statusCode: finalResponse.StatusCode);
                }

                var token = ExtractTokenFromResponse(body);
                if (string.IsNullOrWhiteSpace(token))
                {
                    throw new InvalidOperationException(
                        $"ActTrader auth succeeded but token was missing in response: {TruncateForLog(body)}");
                }

                _cachedToken = token;
                _tokenExpiresAt = DateTime.UtcNow.AddMinutes(lifetime);
                _logger.LogInformation("ActTrader authentication succeeded; token expires at {ExpiresAt:O}.", _tokenExpiresAt);
                return _cachedToken;
            }
        }
        finally
        {
            _authLock.Release();
        }
    }

    public static string? ExtractTokenFromResponse(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;

        var trimmed = body.Trim();
        if (!trimmed.StartsWith('{'))
            return trimmed.Trim('"');

        try
        {
            using var doc = JsonDocument.Parse(trimmed);
            var root = doc.RootElement;

            if (root.TryGetProperty("success", out var successProp) &&
                successProp.ValueKind == JsonValueKind.False)
            {
                var errMsg = root.TryGetProperty("message", out var msgProp) ? msgProp.GetString() : "Unknown error";
                throw new InvalidOperationException($"ActTrader auth API returned success=false: {errMsg}");
            }

            foreach (var key in new[] { "result", "token", "access_token", "data" })
            {
                if (root.TryGetProperty(key, out var prop) && prop.ValueKind == JsonValueKind.String)
                {
                    var val = prop.GetString();
                    if (!string.IsNullOrWhiteSpace(val))
                        return val;
                }
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    private static Uri BuildAuthUri(string endpoint, int lifetimeMinutes)
    {
        var separator = endpoint.Contains('?') ? "&" : "?";
        var url = endpoint.Contains("lifetime=", StringComparison.OrdinalIgnoreCase)
            ? endpoint
            : $"{endpoint}{separator}lifetime={lifetimeMinutes}";
        return new Uri(url, UriKind.Absolute);
    }

    private static string TruncateForLog(string text) =>
        text.Length <= 240 ? text : text[..240] + "...";

    private static string? ExtractErrorMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var msg = root.TryGetProperty("message", out var msgProp) ? msgProp.GetString() : null;
            var code = root.TryGetProperty("code", out var codeProp) ? codeProp.ToString() : null;
            if (!string.IsNullOrWhiteSpace(msg) && !string.IsNullOrWhiteSpace(code))
                return $"code {code}: {msg}";
            return msg;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
