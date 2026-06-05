using System.Text.Json;
using System.Text.RegularExpressions;
using Aj.Api.Core.Error;
using Aj.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Aj.Api.Core.Plugin;

/// <summary>Zarządzanie deskryptorami wtyczek — odpowiednik Javowego PluginDescriptorService.</summary>
public sealed partial class PluginDescriptorService(AjDbContext db)
{
    [GeneratedRegex("^[a-zA-Z0-9_-]+$")]
    private static partial Regex PluginIdPattern();

    /// <summary>Upload manifestu (upsert). Waliduje pluginId, name, url. Błędy → 400 (ArgumentException).</summary>
    public async Task<PluginDescriptor> UploadManifestAsync(
        string pluginId, Dictionary<string, object> manifest, CancellationToken ct)
    {
        if (!PluginIdPattern().IsMatch(pluginId))
            throw new ArgumentException(
                "pluginId must contain only alphanumeric characters, underscores, or hyphens");

        var name = GetString(manifest, "name");
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Manifest must contain a non-blank 'name' field");

        var url = GetString(manifest, "url");
        if (url is not null && !url.StartsWith("http://") && !url.StartsWith("https://"))
            throw new ArgumentException("Manifest 'url' must be an HTTP(S) URL");

        var plugin = await db.Plugins.FirstOrDefaultAsync(p => p.Id == pluginId, ct);
        if (plugin is null)
        {
            plugin = new PluginDescriptor { Id = pluginId, Enabled = true };
            db.Plugins.Add(plugin);
        }

        plugin.Name = name!;
        plugin.Version = GetString(manifest, "version");
        plugin.Url = url;
        plugin.Description = GetString(manifest, "description");
        plugin.Manifest = manifest;

        await db.SaveChangesAsync(ct);
        return plugin;
    }

    public async Task<List<PluginDescriptor>> FindAllEnabledAsync(CancellationToken ct)
        => await db.Plugins.AsNoTracking().Where(p => p.Enabled).ToListAsync(ct);

    public async Task<PluginDescriptor> FindByIdAsync(string pluginId, CancellationToken ct)
        => await db.Plugins.AsNoTracking().FirstOrDefaultAsync(p => p.Id == pluginId, ct)
           ?? throw new EntityNotFoundException("Plugin", pluginId);

    /// <summary>Zwraca wtyczkę tylko jeśli istnieje i jest włączona (autoryzacja dla plugin-data/objects).</summary>
    public async Task<PluginDescriptor> FindEnabledOrThrowAsync(string pluginId, CancellationToken ct)
    {
        var plugin = await FindByIdAsync(pluginId, ct);
        if (!plugin.Enabled)
            throw new EntityNotFoundException("Plugin", pluginId);
        return plugin;
    }

    public async Task DeleteAsync(string pluginId, CancellationToken ct)
    {
        var plugin = await db.Plugins.FirstOrDefaultAsync(p => p.Id == pluginId, ct)
            ?? throw new EntityNotFoundException("Plugin", pluginId);
        db.Plugins.Remove(plugin);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PluginDescriptor> SetEnabledAsync(string pluginId, bool enabled, CancellationToken ct)
    {
        var plugin = await db.Plugins.FirstOrDefaultAsync(p => p.Id == pluginId, ct)
            ?? throw new EntityNotFoundException("Plugin", pluginId);
        plugin.Enabled = enabled;
        await db.SaveChangesAsync(ct);
        return plugin;
    }

    /// <summary>Odczyt pola string z manifestu (wartości z JSONB to JsonElement).</summary>
    private static string? GetString(Dictionary<string, object> manifest, string key)
    {
        if (!manifest.TryGetValue(key, out var v) || v is null) return null;
        return v switch
        {
            JsonElement { ValueKind: JsonValueKind.String } e => e.GetString(),
            JsonElement { ValueKind: JsonValueKind.Null } => null,
            string s => s,
            _ => null
        };
    }
}
