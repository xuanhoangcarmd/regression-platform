using System.Text.Json;

namespace RegressionPlatform.Application.Features.PayloadGenerator;

/// <summary>Reads the Payload Generator's reference lists into <see cref="PayloadOption"/>s.</summary>
public static class PayloadReferenceLists
{
    public static readonly IReadOnlyList<string> Kinds =
    [
        "manufacturer", "year", "make", "model", "trim", "engine", "transmission",
        "oemMake", "oemSystem", "oemSubsystem", "freezeFrameItem",
    ];

    public static string PathOf(string kind) =>
        kind switch
        {
            "oemMake" or "oemSystem" or "oemSubsystem" => "oem-system-enums",
            "freezeFrameItem" => "freeze-frame-items",
            _ => "vin-enums",
        };

    public static IEnumerable<PayloadOption> Read(JsonElement reference, string kind)
    {
        switch (kind)
        {
            case "freezeFrameItem":
                return Array(reference).Select(item => new PayloadOption(
                    null, Str(item, "name") ?? string.Empty, Description: Str(item, "description"), Unit: Str(item, "unit"), Pid: Int(item, "pid")));

            case "oemMake":
            case "oemSystem":
            case "oemSubsystem":
                var property = kind switch { "oemMake" => "makes", "oemSystem" => "system", _ => "subsystem" };
                return Array(Prop(reference, property)).Select(item => new PayloadOption(
                    Int(item, "id"), Str(item, "name") ?? string.Empty, MakeId: Int(item, "makeId")));

            case "manufacturer":
                // manufacturerMake maps a VIN manufacturer id → the OEM make id OEM_DTCs.MakeEnum expects.
                var oemMakeByManufacturer = new Dictionary<int, int>();
                if (Prop(reference, "manufacturerMake") is { ValueKind: JsonValueKind.Object } map)
                {
                    foreach (var entry in map.EnumerateObject())
                    {
                        if (int.TryParse(entry.Name, out var manufacturerId) && entry.Value.TryGetInt32(out var oemMakeId))
                        {
                            oemMakeByManufacturer[manufacturerId] = oemMakeId;
                        }
                    }
                }
                return Array(Prop(reference, "manufacturer")).Select(item =>
                {
                    var id = Int(item, "id");
                    int? oemMake = id is int value && oemMakeByManufacturer.TryGetValue(value, out var mapped) ? mapped : null;
                    return new PayloadOption(id, Str(item, "name") ?? string.Empty, OemMakeId: oemMake);
                });

            default:
                return Array(Prop(reference, kind)).Select(item => new PayloadOption(Int(item, "id"), Str(item, "name") ?? string.Empty));
        }
    }

    /// <summary>Numeric search = exact id; text = every word contained in name / description (case-insensitive).</summary>
    public static bool Matches(PayloadOption option, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return true;
        }
        var text = search.Trim();
        if (int.TryParse(text, out var id) && option.Id == id)
        {
            return true;
        }
        // Punctuation/spaces are ignored on both sides, so 'f-150', 'F 150' and 'f150' all find 'F150'.
        var haystack = Compact($"{option.Name} {option.Description}");
        var whole = Compact(text);
        return haystack.Contains(whole, StringComparison.Ordinal)
            || text.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word => haystack.Contains(Compact(word), StringComparison.Ordinal));
    }

    private static string Compact(string text) => new(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static JsonElement Prop(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value : default;

    private static IEnumerable<JsonElement> Array(JsonElement element) =>
        element.ValueKind == JsonValueKind.Array ? element.EnumerateArray() : [];

    private static string? Str(JsonElement element, string name) =>
        Prop(element, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    private static int? Int(JsonElement element, string name) =>
        Prop(element, name) is { ValueKind: JsonValueKind.Number } value && value.TryGetInt32(out var number) ? number : null;
}
