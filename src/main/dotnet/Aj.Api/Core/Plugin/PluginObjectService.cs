using Aj.Api.Core.Error;
using Aj.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Aj.Api.Core.Plugin;

/// <summary>
/// Obiekty należące do wtyczki (kolekcje) — odpowiednik Javowego PluginObjectService.
/// Odczyty z filtrami JSONB delegowane do DbPluginObjectQueryService (Dapper).
/// Wszystkie operacje wymagają plugin enabled.
/// </summary>
public sealed class PluginObjectService(
    AjDbContext db,
    PluginDescriptorService pluginService,
    DbPluginObjectQueryService queryService)
{
    public async Task<List<PluginObjectResponse>> ListAsync(
        string pluginId, string? objectType, EntityType? entityType, long? entityId,
        string? filter, int limit, CancellationToken ct)
    {
        await pluginService.FindEnabledOrThrowAsync(pluginId, ct);
        return await queryService.FindByFilterAsync(pluginId, objectType, entityType, entityId, filter, limit, ct);
    }

    public async Task<List<PluginObjectResponse>> ListByEntityAsync(
        string pluginId, EntityType entityType, long entityId, string? filter, int limit, CancellationToken ct)
    {
        await pluginService.FindEnabledOrThrowAsync(pluginId, ct);
        return await queryService.FindByFilterAsync(pluginId, null, entityType, entityId, filter, limit, ct);
    }

    public async Task<PluginObject> GetAsync(
        string pluginId, string objectType, string objectId, CancellationToken ct)
    {
        await pluginService.FindEnabledOrThrowAsync(pluginId, ct);
        return await db.PluginObjects.AsNoTracking().FirstOrDefaultAsync(
                o => o.PluginId == pluginId && o.ObjectType == objectType && o.ObjectId == objectId, ct)
            ?? throw new EntityNotFoundException("PluginObject", objectId);
    }

    public async Task<PluginObject> SaveAsync(
        string pluginId, string objectType, string objectId, Dictionary<string, object> data,
        EntityType? entityType, long? entityId, CancellationToken ct)
    {
        await pluginService.FindEnabledOrThrowAsync(pluginId, ct);

        var obj = await db.PluginObjects.FirstOrDefaultAsync(
            o => o.PluginId == pluginId && o.ObjectType == objectType && o.ObjectId == objectId, ct);
        if (obj is null)
        {
            obj = new PluginObject { PluginId = pluginId, ObjectType = objectType, ObjectId = objectId };
            db.PluginObjects.Add(obj);
        }
        obj.Data = data;
        obj.EntityType = entityType; // oba null → czyści binding (explicit intent, jak Java)
        obj.EntityId = entityId;
        await db.SaveChangesAsync(ct);
        return obj;
    }

    public async Task DeleteAsync(
        string pluginId, string objectType, string objectId, CancellationToken ct)
    {
        await pluginService.FindEnabledOrThrowAsync(pluginId, ct);
        var obj = await db.PluginObjects.FirstOrDefaultAsync(
                o => o.PluginId == pluginId && o.ObjectType == objectType && o.ObjectId == objectId, ct)
            ?? throw new EntityNotFoundException("PluginObject", objectId);
        db.PluginObjects.Remove(obj);
        await db.SaveChangesAsync(ct);
    }
}
