using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace TradingPlatform.Api.Services;

/// <summary>
/// Parses HTTP WWW-Authenticate Digest/Basic challenges and constructs RFC 2617/7616 Authorization headers.
/// </summary>
public static partial class DigestAuthHelper
{
    public sealed record DigestChallenge(
        string Realm,
        string Nonce,
        string? Qop,
        string? Opaque,
        string? Algorithm);

    [GeneratedRegex(@"(\w+)\s*=\s*(?:""([^""]*)""|([^,\s]+))", RegexOptions.Compiled)]
    private static partial Regex ParamRegex();

    public static bool IsDigestChallenge(string? wwwAuthenticateHeader) =>
        !string.IsNullOrWhiteSpace(wwwAuthenticateHeader) &&
        wwwAuthenticateHeader.TrimStart().StartsWith("Digest ", StringComparison.OrdinalIgnoreCase);

    public static bool IsBasicChallenge(string? wwwAuthenticateHeader) =>
        !string.IsNullOrWhiteSpace(wwwAuthenticateHeader) &&
        wwwAuthenticateHeader.TrimStart().StartsWith("Basic", StringComparison.OrdinalIgnoreCase);

    public static DigestChallenge? ParseDigestChallenge(string? headerValue)
    {
        if (!IsDigestChallenge(headerValue))
            return null;

        var rawParams = headerValue!.TrimStart()["Digest ".Length..];
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (Match match in ParamRegex().Matches(rawParams))
        {
            var key = match.Groups[1].Value;
            var val = match.Groups[2].Success ? match.Groups[2].Value : match.Groups[3].Value;
            dict[key] = val;
        }

        if (!dict.TryGetValue("realm", out var realm) || !dict.TryGetValue("nonce", out var nonce))
            return null;

        dict.TryGetValue("qop", out var qop);
        dict.TryGetValue("opaque", out var opaque);
        dict.TryGetValue("algorithm", out var algorithm);

        return new DigestChallenge(
            Realm: realm,
            Nonce: nonce,
            Qop: qop,
            Opaque: opaque,
            Algorithm: string.IsNullOrWhiteSpace(algorithm) ? null : algorithm);
    }

    public static string BuildDigestHeader(
        DigestChallenge challenge,
        string username,
        string password,
        string method,
        string uriPathAndQuery,
        string? cnonce = null,
        string nc = "00000001")
    {
        var algorithm = challenge.Algorithm;
        var isSha256 = algorithm?.StartsWith("SHA-256", StringComparison.OrdinalIgnoreCase) == true;
        var ha1 = ComputeHash($"{username}:{challenge.Realm}:{password}", isSha256);

        if (algorithm?.EndsWith("-sess", StringComparison.OrdinalIgnoreCase) == true)
        {
            cnonce ??= GenerateCnonce();
            ha1 = ComputeHash($"{ha1}:{challenge.Nonce}:{cnonce}", isSha256);
        }

        var ha2 = ComputeHash($"{method.ToUpperInvariant()}:{uriPathAndQuery}", isSha256);

        var selectedQop = SelectQop(challenge.Qop);
        string responseHash;
        if (!string.IsNullOrEmpty(selectedQop))
        {
            cnonce ??= GenerateCnonce();
            responseHash = ComputeHash($"{ha1}:{challenge.Nonce}:{nc}:{cnonce}:{selectedQop}:{ha2}", isSha256);
        }
        else
        {
            responseHash = ComputeHash($"{ha1}:{challenge.Nonce}:{ha2}", isSha256);
        }

        var sb = new StringBuilder();
        sb.Append($"Digest username=\"{EscapeQuoted(username)}\"");
        sb.Append($", realm=\"{EscapeQuoted(challenge.Realm)}\"");
        sb.Append($", nonce=\"{EscapeQuoted(challenge.Nonce)}\"");
        sb.Append($", uri=\"{EscapeQuoted(uriPathAndQuery)}\"");
        sb.Append($", response=\"{responseHash}\"");

        if (!string.IsNullOrEmpty(algorithm))
            sb.Append($", algorithm={algorithm}");

        if (!string.IsNullOrEmpty(challenge.Opaque))
            sb.Append($", opaque=\"{EscapeQuoted(challenge.Opaque)}\"");

        if (!string.IsNullOrEmpty(selectedQop))
        {
            sb.Append($", qop=\"{selectedQop}\"");
            sb.Append($", nc={nc}");
            sb.Append($", cnonce=\"{cnonce}\"");
        }

        return sb.ToString();
    }

    public static string BuildBasicHeader(string username, string password)
    {
        var raw = Encoding.UTF8.GetBytes($"{username}:{password}");
        return $"Basic {Convert.ToBase64String(raw)}";
    }

    private static string? SelectQop(string? qopList)
    {
        if (string.IsNullOrWhiteSpace(qopList))
            return null;

        var parts = qopList.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.FirstOrDefault(p => p.Equals("auth", StringComparison.OrdinalIgnoreCase))
               ?? parts.FirstOrDefault();
    }

    private static string ComputeHash(string input, bool sha256)
    {
        var bytes = Encoding.UTF8.GetBytes(input);
        var hash = sha256 ? SHA256.HashData(bytes) : MD5.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string GenerateCnonce()
    {
        Span<byte> buffer = stackalloc byte[8];
        RandomNumberGenerator.Fill(buffer);
        return Convert.ToHexString(buffer).ToLowerInvariant();
    }

    private static string EscapeQuoted(string value) =>
        value.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
