namespace Aj.Api.Core.Plugin;

/// <summary>DTO obiektu wtyczki — kształt zgodny z Javowym PluginObjectResponse (camelCase).</summary>
public sealed record PluginObjectResponse(
    long Id,
    string PluginId,
    string ObjectType,
    string ObjectId,
    Dictionary<string, object> Data,
    EntityType? EntityType,
    long? EntityId,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static PluginObjectResponse From(PluginObject o) =>
        new(o.Id, o.PluginId, o.ObjectType, o.ObjectId, o.Data,
            o.EntityType, o.EntityId, o.CreatedAt, o.UpdatedAt);
}
