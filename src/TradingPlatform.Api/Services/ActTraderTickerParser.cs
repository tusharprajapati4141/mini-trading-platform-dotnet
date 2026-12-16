using System.Globalization;
using System.Text.Json;

namespace TradingPlatform.Api.Services;

public sealed record ParsedTickerMessage(
    string Symbol,
    decimal Bid,
    decimal Ask,
    string? SourceTime);

/// <summary>
/// Parses ActTrader WebSocket JSON messages gracefully, handling both documented ticker arrays,
/// bare JSON arrays, single-object payloads, heartbeat strings, and placeholder zero ticks.
/// </summary>
public static class ActTraderTickerParser
{
    public static IReadOnlyList<ParsedTickerMessage> Parse(string rawJson, ILogger? logger = null)
    {
        if (string.IsNullOrWhiteSpace(rawJson) ||
            string.Equals(rawJson.Trim(), "heartbeat", StringComparison.OrdinalIgnoreCase))
        {
            return Array.Empty<ParsedTickerMessage>();
        }

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            var root = doc.RootElement;

            // Bare JSON array of ticks: [ { "m"/"s": "BTC-USD", "bid": ..., "ask": ..., "time": ... } ]
            if (root.ValueKind == JsonValueKind.Array)
                return ExtractFromPayload(root);

            if (root.ValueKind != JsonValueKind.Object)
                return Array.Empty<ParsedTickerMessage>();

            // Documented format: { "event": "ticker", "payload": [ { "m": "BTC-USD", "time": "...", "bid": ..., "ask": ... } ] }
            if (root.TryGetProperty("event", out var eventProp))
            {
                var eventName = eventProp.GetString();
                if (!string.Equals(eventName, "ticker", StringComparison.OrdinalIgnoreCase))
                    return Array.Empty<ParsedTickerMessage>();

                if (!root.TryGetProperty("payload", out var payload))
                    return Array.Empty<ParsedTickerMessage>();

                return ExtractFromPayload(payload);
            }

            if (root.TryGetProperty("payload", out var directPayload))
                return ExtractFromPayload(directPayload);

            if (TryParseSingleItem(root, out var directItem))
                return new[] { directItem };

            return Array.Empty<ParsedTickerMessage>();
        }
        catch (JsonException ex)
        {
            logger?.LogWarning(ex, "Malformed WebSocket JSON ignored: {Snippet}",
                rawJson.Length > 180 ? rawJson[..180] + "..." : rawJson);
            return Array.Empty<ParsedTickerMessage>();
        }
    }

    private static IReadOnlyList<ParsedTickerMessage> ExtractFromPayload(JsonElement payload)
    {
        var results = new List<ParsedTickerMessage>();

        if (payload.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in payload.EnumerateArray())
            {
                if (TryParseSingleItem(item, out var parsed))
                    results.Add(parsed);
            }
        }
        else if (payload.ValueKind == JsonValueKind.Object)
        {
            if (TryParseSingleItem(payload, out var parsed))
                results.Add(parsed);
        }

        return results;
    }

    private static bool TryParseSingleItem(JsonElement item, out ParsedTickerMessage parsed)
    {
        parsed = default!;
        if (item.ValueKind != JsonValueKind.Object)
            return false;

        var symbol = TryGetString(item, "m", "symbol", "instrument", "s");
        if (string.IsNullOrWhiteSpace(symbol))
            return false;

        var bid = TryGetDecimal(item, "bid", "b", "Bid");
        var ask = TryGetDecimal(item, "ask", "a", "Ask");
        var last = TryGetDecimal(item, "last", "price", "p");

        if (!bid.HasValue && !ask.HasValue && last.HasValue)
        {
            bid = last;
            ask = last;
        }

        var finalBid = bid ?? 0m;
        var finalAsk = ask ?? 0m;

        // Ignore placeholder zero ticks (e.g., bid=0, ask=0 from unentitled demo accounts)
        if (finalBid <= 0 || finalAsk <= 0)
            return false;

        var time = TryGetString(item, "time", "timestamp", "t");
        parsed = new ParsedTickerMessage(symbol.Trim().ToUpperInvariant(), finalBid, finalAsk, time);
        return true;
    }

    private static string? TryGetString(JsonElement obj, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (obj.TryGetProperty(key, out var prop) && prop.ValueKind == JsonValueKind.String)
                return prop.GetString();
        }
        return null;
    }

    private static decimal? TryGetDecimal(JsonElement obj, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (!obj.TryGetProperty(key, out var prop))
                continue;

            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDecimal(out var decVal))
                return decVal;

            if (prop.ValueKind == JsonValueKind.String &&
                decimal.TryParse(prop.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedVal))
            {
                return parsedVal;
            }
        }
        return null;
    }
}
