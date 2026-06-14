using System.Text.Json;

namespace SearchHitAggregator.Web.Services;

public static class SearchHitCountParser
{
    private static readonly string[] HitCountPropertyNames =
        ["hits", "totalHits", "totalSearchHits", "total", "count"];

    public static long Parse(string json, string providerName)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (TryReadHitCount(document.RootElement, out var hitCount))
            {
                return hitCount;
            }
        }
        catch (JsonException exception)
        {
            throw new SearchProviderException($"{providerName} returned invalid JSON.", exception);
        }

        throw new SearchProviderException($"{providerName} response did not contain a supported hit-count field.");
    }

    private static bool TryReadHitCount(JsonElement element, out long hitCount)
    {
        if (TryReadNumber(element, out hitCount))
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        foreach (var propertyName in HitCountPropertyNames)
        {
            if (element.TryGetProperty(propertyName, out var property) && TryReadNumber(property, out hitCount))
            {
                return true;
            }
        }

        hitCount = 0;
        return false;
    }

    private static bool TryReadNumber(JsonElement element, out long value)
    {
        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt64(out value))
        {
            return true;
        }

        if (element.ValueKind == JsonValueKind.String && long.TryParse(element.GetString(), out value))
        {
            return true;
        }

        value = 0;
        return false;
    }
}
