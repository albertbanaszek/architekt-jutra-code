using System.Text.Json;

namespace Aj.Api.Core.Plugin;

/// <summary>
/// DTO odpowiedzi wtyczki — kształt zgodny z Javowym PluginResponse.
/// extensionPoints wyciągane z manifestu (klucz "extensionPoints").
/// </summary>
public sealed record PluginResponse(
    string Id,
    string Name,
    string? Version,
    string? Url,
    string? Description,
    bool Enabled,
    List<Dictionary<string, object>> ExtensionPoints)
{
    public static PluginResponse From(PluginDescriptor plugin)
    {
        var extensionPoints = new List<Dictionary<string, object>>();
        if (plugin.Manifest.TryGetValue("extensionPoints", out var raw))
        {
            // Manifest pochodzi z JSONB → wartości to JsonElement.
            if (raw is JsonElement { ValueKind: JsonValueKind.Array } arr)
            {
                foreach (var item in arr.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.Object)
                        extensionPoints.Add(JsonElementToDict(item));
                }
            }
        }

        return new PluginResponse(
            plugin.Id, plugin.Name, plugin.Version, plugin.Url,
            plugin.Description, plugin.Enabled, extensionPoints);
    }

    private static Dictionary<string, object> JsonElementToDict(JsonElement obj)
    {
        var dict = new Dictionary<string, object>();
        foreach (var prop in obj.EnumerateObject())
            dict[prop.Name] = JsonElementToValue(prop.Value);
        return dict;
    }

    private static object JsonElementToValue(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.String => e.GetString()!,
        JsonValueKind.Number => e.TryGetInt64(out var l) ? l : e.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Object => JsonElementToDict(e),
        JsonValueKind.Array => e.EnumerateArray().Select(JsonElementToValue).ToList(),
        _ => null!
    };
}
