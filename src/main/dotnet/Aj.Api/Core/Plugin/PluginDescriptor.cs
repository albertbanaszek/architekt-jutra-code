namespace Aj.Api.Core.Plugin;

/// <summary>
/// Deskryptor wtyczki — tabela "plugins". UWAGA: PK to string (pluginId z URL),
/// nie sekwencja — dlatego NIE dziedziczy z BaseEntity.
/// </summary>
public sealed class PluginDescriptor
{
    public string Id { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Version { get; set; }
    public string? Url { get; set; }
    public string? Description { get; set; }
    public bool Enabled { get; set; } = true;

    /// <summary>JSONB: pełny manifest wtyczki (extensionPoints itd.).</summary>
    public Dictionary<string, object> Manifest { get; set; } = new();

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
