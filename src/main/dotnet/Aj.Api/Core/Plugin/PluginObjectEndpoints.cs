using Aj.Api.Core.Error;
using Aj.Api.Core.Security;
using FastEndpoints;

namespace Aj.Api.Core.Plugin;

// Obiekty wtyczki: /api/plugins/{pluginId}/objects[...]. Odpowiednik PluginObjectController.

internal static class PluginObjectLimits
{
    public const int Default = 1000;
}

/// <summary>Wspólne query params dla list (entityType/entityId/filter/limit).</summary>
public sealed class ObjectListRequest
{
    [QueryParam] public string? EntityType { get; set; }
    [QueryParam] public long? EntityId { get; set; }
    [QueryParam] public string? Filter { get; set; }
    [QueryParam] public int Limit { get; set; } = PluginObjectLimits.Default;

    public EntityType? ParseEntityType()
    {
        if (EntityType is null) return null;
        if (Enum.TryParse<EntityType>(EntityType, out var et)) return et;
        throw new ArgumentException($"Invalid entityType: {EntityType}");
    }
}

/// <summary>GET /api/plugins/{pluginId}/objects — cross-type, wymaga entityType+entityId.</summary>
public sealed class ListObjectsByEntityEndpoint(PluginObjectService service)
    : Endpoint<ObjectListRequest, List<PluginObjectResponse>>
{
    public override void Configure()
    {
        Get("/api/plugins/{pluginId}/objects");
        Policies(AuthPolicies.Read);
    }

    public override async Task HandleAsync(ObjectListRequest req, CancellationToken ct)
    {
        var et = req.ParseEntityType();
        if (et is null || req.EntityId is null)
            throw new ArgumentException("Both entityType and entityId are required for cross-type listing");

        var limit = Math.Min(req.Limit, PluginObjectLimits.Default);
        var result = await service.ListByEntityAsync(
            Route<string>("pluginId")!, et.Value, req.EntityId.Value, req.Filter, limit, ct);
        await Send.OkAsync(result, ct);
    }
}

/// <summary>GET /api/plugins/{pluginId}/objects/{objectType} — lista typu (entity para razem-albo-wcale).</summary>
public sealed class ListObjectsEndpoint(PluginObjectService service)
    : Endpoint<ObjectListRequest, List<PluginObjectResponse>>
{
    public override void Configure()
    {
        Get("/api/plugins/{pluginId}/objects/{objectType}");
        Policies(AuthPolicies.Read);
    }

    public override async Task HandleAsync(ObjectListRequest req, CancellationToken ct)
    {
        var et = req.ParseEntityType();
        if ((et is null) != (req.EntityId is null))
            throw new ArgumentException("Both entityType and entityId must be provided together or both absent");

        var limit = Math.Min(req.Limit, PluginObjectLimits.Default);
        var result = await service.ListAsync(
            Route<string>("pluginId")!, Route<string>("objectType")!, et, req.EntityId, req.Filter, limit, ct);
        await Send.OkAsync(result, ct);
    }
}

/// <summary>GET /api/plugins/{pluginId}/objects/{objectType}/{objectId} — pojedynczy (404).</summary>
public sealed class GetObjectEndpoint(PluginObjectService service)
    : EndpointWithoutRequest<PluginObjectResponse>
{
    public override void Configure()
    {
        Get("/api/plugins/{pluginId}/objects/{objectType}/{objectId}");
        Policies(AuthPolicies.Read);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var obj = await service.GetAsync(
            Route<string>("pluginId")!, Route<string>("objectType")!, Route<string>("objectId")!, ct);
        await Send.OkAsync(PluginObjectResponse.From(obj), ct);
    }
}

/// <summary>PUT /api/plugins/{pluginId}/objects/{objectType}/{objectId} — upsert (200).</summary>
public sealed class SaveObjectEndpoint(PluginObjectService service)
    : Endpoint<Dictionary<string, object>, PluginObjectResponse>
{
    public override void Configure()
    {
        Put("/api/plugins/{pluginId}/objects/{objectType}/{objectId}");
        Policies(AuthPolicies.Edit);
    }

    public override async Task HandleAsync(Dictionary<string, object> data, CancellationToken ct)
    {
        // entityType/entityId z query (body to czyste data, jak w Javie @RequestBody Map).
        var entityTypeRaw = Query<string?>("entityType", isRequired: false);
        var entityId = Query<long?>("entityId", isRequired: false);

        EntityType? entityType = null;
        if (entityTypeRaw is not null)
        {
            if (!Enum.TryParse<EntityType>(entityTypeRaw, out var et))
                throw new ArgumentException($"Invalid entityType: {entityTypeRaw}");
            entityType = et;
        }
        if ((entityType is null) != (entityId is null))
            throw new ArgumentException("Both entityType and entityId must be provided together or both absent");

        var obj = await service.SaveAsync(
            Route<string>("pluginId")!, Route<string>("objectType")!, Route<string>("objectId")!,
            data, entityType, entityId, ct);
        await Send.OkAsync(PluginObjectResponse.From(obj), ct);
    }
}

/// <summary>DELETE /api/plugins/{pluginId}/objects/{objectType}/{objectId} — usunięcie (204, 404).</summary>
public sealed class DeleteObjectEndpoint(PluginObjectService service)
    : EndpointWithoutRequest
{
    public override void Configure()
    {
        Delete("/api/plugins/{pluginId}/objects/{objectType}/{objectId}");
        Policies(AuthPolicies.Edit);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        await service.DeleteAsync(
            Route<string>("pluginId")!, Route<string>("objectType")!, Route<string>("objectId")!, ct);
        await Send.NoContentAsync(ct);
    }
}
