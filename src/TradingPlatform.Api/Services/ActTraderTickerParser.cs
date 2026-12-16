using System.Globalization;
using System.Text.Json;

namespace TradingPlatform.Api.Services;

public sealed record ParsedTickerMessage(
    string Symbol,
    decimal Bid,
    decimal Ask,
    string? SourceTime);

public sealed record TickerParseResult(
    IReadOnlyList<ParsedTickerMessage> Ticks,
    int ZeroPlaceholderCount);

/// <summary>
/// Parses ActTrader WebSocket JSON messages gracefully, handling documented ticker objects,
/// bare JSON arrays, single-object payloads, heartbeat strings, and placeholder zero ticks.
/// </summary>
public static class ActTraderTickerParser
{
    public static IReadOnlyList<ParsedTickerMessage> Parse(string rawJson, ILogger? logger = null) =>
        ParseDetailed(rawJson, logger).Ticks;

    public static TickerParseResult ParseDetailed(string rawJson, ILogger? logger = null)
    {
        if (string.IsNullOrWhiteSpace(rawJson) ||
            string.Equals(rawJson.Trim(), "heartbeat", StringComparison.OrdinalIgnoreCase))
        {
            return new TickerParseResult(Array.Empty<ParsedTickerMessage>(), 0);
        }

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            var root = doc.RootElement;

            if (root.ValueKind == JsonValueKind.Array)
                return ExtractFromPayload(root);

            if (root.ValueKind != JsonValueKind.Object)
                return new TickerParseResult(Array.Empty<ParsedTickerMessage>(), 0);

            if (root.TryGetProperty("event", out var eventProp))
            {
                var eventName = eventProp.GetString();
                if (!string.Equals(eventName, "ticker", StringComparison.OrdinalIgnoreCase))
                    return new TickerParseResult(Array.Empty<ParsedTickerMessage>(), 0);

                if (!root.TryGetProperty("payload", out var payload))
                    return new TickerParseResult(Array.Empty<ParsedTickerMessage>(), 0);

                return ExtractFromPayload(payload);
            }

            if (root.TryGetProperty("payload", out var directPayload))
                return ExtractFromPayload(directPayload);

            var (ok, isZero, directItem) = TryParseSingleItem(root);
            if (ok)
                return new TickerParseResult(new[] { directItem }, 0);

            return new TickerParseResult(Array.Empty<ParsedTickerMessage>(), isZero ? 1 : 0);
        }
        catch (JsonException ex)
        {
            logger?.LogWarning(ex, "Malformed WebSocket JSON ignored: {Snippet}",
                rawJson.Length > 180 ? rawJson[..180] + "..." : rawJson);
            return new TickerParseResult(Array.Empty<ParsedTickerMessage>(), 0);
        }
    }

    private static TickerParseResult ExtractFromPayload(JsonElement payload)
    {
        var results = new List<ParsedTickerMessage>();
        var zeroCount = 0;

        if (payload.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in payload.EnumerateArray())
            {
                var (ok, isZero, parsed) = TryParseSingleItem(item);
                if (ok) results.Add(parsed);
                else if (isZero) zeroCount++;
            }
        }
        else if (payload.ValueKind == JsonValueKind.Object)
        {
            var (ok, isZero, parsed) = TryParseSingleItem(payload);
            if (ok) results.Add(parsed);
            else if (isZero) zeroCount++;
        }

        return new TickerParseResult(results, zeroCount);
    }

    private static (bool Ok, bool IsZeroPlaceholder, ParsedTickerMessage Parsed) TryParseSingleItem(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
            return (false, false, default!);

        var symbol = TryGetString(item, "m", "symbol", "instrument", "s");
        if (string.IsNullOrWhiteSpace(symbol))
            return (false, false, default!);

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

        if (finalBid <= 0 || finalAsk <= 0)
            return (false, true, default!);

        var time = TryGetString(item, "time", "timestamp", "t");
        return (true, false, new ParsedTickerMessage(symbol.Trim().ToUpperInvariant(), finalBid, finalAsk, time));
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
