using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace RegressionPlatform.Application.Features.Compare.Review;

/// <summary>Helpers that turn raw diff entries into the normalized review shape (typed values, severity, paging).</summary>
public static partial class ReviewValues
{
    /// <summary>Values longer than this (compact JSON) are replaced by a string preview and flagged truncated.</summary>
    public const int MaxValueChars = 300;

    /// <summary>A diff value prepared for output, plus a key that identifies the full value for de-duplication.</summary>
    public readonly record struct PreparedValue(JsonElement? Value, string Type, bool Truncated, string Key);

    /// <summary>
    /// Converts a diff value. <paramref name="missing"/> = the field does not exist on that side
    /// (old of FieldAdded, new of FieldRemoved), which is different from an explicit JSON null.
    /// </summary>
    public static PreparedValue Prepare(JsonNode? node, bool missing)
    {
        if (missing)
        {
            return new PreparedValue(null, "missing", false, "<missing>");
        }
        if (node is null)
        {
            return new PreparedValue(null, "null", false, "null");
        }

        var type = node switch
        {
            JsonObject => "object",
            JsonArray => "array",
            JsonValue value => value.GetValueKind() switch
            {
                JsonValueKind.String => "string",
                JsonValueKind.Number => "number",
                JsonValueKind.True or JsonValueKind.False => "boolean",
                _ => "null",
            },
            _ => "null",
        };

        var json = node.ToJsonString();
        if (json.Length <= MaxValueChars)
        {
            using var document = JsonDocument.Parse(json);
            return new PreparedValue(document.RootElement.Clone(), type, false, json);
        }

        // Long value: keep a readable preview; the key still distinguishes different full values.
        var text = node is JsonValue stringValue && stringValue.TryGetValue<string>(out var s) ? s : json;
        var preview = text[..Math.Min(text.Length, MaxValueChars)] + "…";
        var key = $"{json[..MaxValueChars]}#{json.Length}#{json.GetHashCode()}";
        return new PreparedValue(JsonSerializer.SerializeToElement(preview), type, true, key);
    }

    /// <summary>Breaking = can break consumers; Additive = new field; Value / Order = content or ordering changed.</summary>
    public static string Severity(string changeType) =>
        changeType switch
        {
            "FieldRemoved" or "TypeChanged" => "Breaking",
            "FieldAdded" => "Additive",
            "OrderChanged" => "Order",
            _ => "Value",
        };

    /// <summary>Most serious first: FieldRemoved, TypeChanged, FieldAdded, ValueChanged, OrderChanged, others.</summary>
    public static int SeverityRank(string changeType) =>
        changeType switch
        {
            "FieldRemoved" => 0,
            "TypeChanged" => 1,
            "FieldAdded" => 2,
            "ValueChanged" => 3,
            "OrderChanged" => 4,
            _ => 5,
        };

    /// <summary><c>Monitors[3].Name</c> → <c>Monitors[*].Name</c>.</summary>
    public static string NormalizePath(string path) => ArrayIndexPattern().Replace(path, "[*]");

    /// <summary>Text cut to <see cref="MaxValueChars"/> (for error messages).</summary>
    public static string? Cut(string? text) =>
        text is null || text.Length <= MaxValueChars ? text : text[..MaxValueChars] + "…";

    /// <summary>Slices an ordered list into one page (pageNumber is 1-based).</summary>
    public static ReviewPage<T> Page<T>(IReadOnlyList<T> source, int pageNumber, int pageSize)
    {
        var totalPages = source.Count == 0 ? 0 : (int)Math.Ceiling(source.Count / (double)pageSize);
        var items = source.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
        var hasNext = pageNumber < totalPages;
        return new ReviewPage<T>(
            items,
            new ReviewPageInfo(pageNumber, pageSize, items.Count, source.Count, totalPages, hasNext, hasNext ? pageNumber + 1 : null)
        );
    }

    [GeneratedRegex(@"\[\d+\]")]
    private static partial Regex ArrayIndexPattern();
}
