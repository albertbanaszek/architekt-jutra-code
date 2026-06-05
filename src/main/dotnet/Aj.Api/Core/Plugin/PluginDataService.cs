using Aj.Api.Core.Error;
using Aj.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Aj.Api.Core.Plugin;

/// <summary>
/// Dane wtyczki przypięte do produktu (kolumna products.plugin_data, JSONB).
/// Namespace per pluginId — każda wtyczka widzi tylko swój węzeł. Jak Javowy PluginDataService.
/// Wymaga, by wtyczka istniała i była włączona (autoryzacja serwerowa).
/// </summary>
public sealed class PluginDataService(AjDbContext db, PluginDescriptorService pluginService)
{
    public async Task<Dictionary<string, object>> GetDataAsync(
        string pluginId, long productId, CancellationToken ct)
    {
        await pluginService.FindEnabledOrThrowAsync(pluginId, ct);
        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId, ct)
            ?? throw new EntityNotFoundException("Product", productId);

        if (product.PluginData is null || !product.PluginData.TryGetValue(pluginId, out var node))
            return new Dictionary<string, object>();

        return AsDictionary(node);
    }

    public async Task SetDataAsync(
        string pluginId, long productId, Dictionary<string, object> data, CancellationToken ct)
    {
        await pluginService.FindEnabledOrThrowAsync(pluginId, ct);
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == productId, ct)
            ?? throw new EntityNotFoundException("Product", productId);

        // Nowa instancja słownika — by EF wykrył zmianę JSONB (jak new HashMap w Javie).
        var pluginData = product.PluginData is null
            ? new Dictionary<string, object>()
            : new Dictionary<string, object>(product.PluginData);
        pluginData[pluginId] = data; // podmiana TYLKO swojego węzła
        product.PluginData = pluginData;
        await db.SaveChangesAsync(ct);
    }

    public async Task RemoveDataAsync(string pluginId, long productId, CancellationToken ct)
    {
        await pluginService.FindEnabledOrThrowAsync(pluginId, ct);
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == productId, ct)
            ?? throw new EntityNotFoundException("Product", productId);

        if (product.PluginData is not null && product.PluginData.ContainsKey(pluginId))
        {
            var pluginData = new Dictionary<string, object>(product.PluginData);
            pluginData.Remove(pluginId);
            product.PluginData = pluginData;
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>Węzeł wtyczki z JSONB jest JsonElement (obiekt) — rozpakuj do Dictionary.</summary>
    private static Dictionary<string, object> AsDictionary(object node)
    {
        if (node is Dictionary<string, object> d) return d;
        if (node is System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Object } e)
        {
            var dict = new Dictionary<string, object>();
            foreach (var p in e.EnumerateObject())
                dict[p.Name] = JsonValue(p.Value);
            return dict;
        }
        return new Dictionary<string, object>();
    }

    private static object JsonValue(System.Text.Json.JsonElement e)
    {
        return e.ValueKind switch
        {
            System.Text.Json.JsonValueKind.String => e.GetString()!,
            System.Text.Json.JsonValueKind.Number => e.TryGetInt64(out var l) ? l : e.GetDouble(),
            System.Text.Json.JsonValueKind.True => true,
            System.Text.Json.JsonValueKind.False => false,
            System.Text.Json.JsonValueKind.Object => AsDictionary(e),
            System.Text.Json.JsonValueKind.Array =>
                e.EnumerateArray().Select(JsonValue).ToList(),
            _ => null!
        };
    }
}
