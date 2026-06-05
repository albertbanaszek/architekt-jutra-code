using Aj.Api.Core;

namespace Aj.Api.Core.Plugin;

/// <summary>
/// Obiekt należący do wtyczki — tabela "plugin_objects".
/// Unikalność: (pluginId, objectType, objectId). data to JSONB.
/// entityType/entityId — opcjonalne dowiązanie do encji hosta (oba albo żadne).
/// </summary>
public sealed class PluginObject : BaseEntity
{
    public string PluginId { get; set; } = null!;
    public string ObjectType { get; set; } = null!;
    public string ObjectId { get; set; } = null!;

    public Dictionary<string, object> Data { get; set; } = new();

    public EntityType? EntityType { get; set; }
    public long? EntityId { get; set; }
}
