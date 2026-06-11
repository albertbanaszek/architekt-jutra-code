using Aj.Api.Core.Security;
using FastEndpoints;

namespace Aj.Api.Core.Plugin;

// REPR: odpowiednik metod PluginController w Javie. Ścieżki /api/plugins.

/// <summary>PUT /api/plugins/{pluginId}/manifest — upload manifestu (upsert, 200).</summary>
public sealed class UploadManifestEndpoint(PluginDescriptorService service)
    : Endpoint<Dictionary<string, object>, PluginResponse>
{
    public override void Configure()
    {
        Put("/api/plugins/{pluginId}/manifest");
        Policies(AuthPolicies.PluginManagement);
    }

    public override async Task HandleAsync(Dictionary<string, object> manifest, CancellationToken ct)
    {
        var pluginId = Route<string>("pluginId")!;
        var plugin = await service.UploadManifestAsync(pluginId, manifest, ct);
        await Send.OkAsync(PluginResponse.From(plugin), ct);
    }
}

/// <summary>GET /api/plugins — lista (tylko enabled).</summary>
public sealed class ListPluginsEndpoint(PluginDescriptorService service)
    : EndpointWithoutRequest<List<PluginResponse>>
{
    public override void Configure()
    {
        Get("/api/plugins");
        Policies(AuthPolicies.Read);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var plugins = await service.FindAllEnabledAsync(ct);
        await Send.OkAsync(plugins.Select(PluginResponse.From).ToList(), ct);
    }
}

/// <summary>GET /api/plugins/{pluginId} — pojedyncza (404 gdy brak).</summary>
public sealed class GetPluginEndpoint(PluginDescriptorService service)
    : EndpointWithoutRequest<PluginResponse>
{
    public override void Configure()
    {
        Get("/api/plugins/{pluginId}");
        Policies(AuthPolicies.Read);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var plugin = await service.FindByIdAsync(Route<string>("pluginId")!, ct);
        await Send.OkAsync(PluginResponse.From(plugin), ct);
    }
}

/// <summary>DELETE /api/plugins/{pluginId} — usunięcie (204, 404 gdy brak).</summary>
public sealed class DeletePluginEndpoint(PluginDescriptorService service)
    : EndpointWithoutRequest
{
    public override void Configure()
    {
        Delete("/api/plugins/{pluginId}");
        Policies(AuthPolicies.PluginManagement);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        await service.DeleteAsync(Route<string>("pluginId")!, ct);
        await Send.NoContentAsync(ct);
    }
}

/// <summary>PATCH /api/plugins/{pluginId}/enabled — włącz/wyłącz (200, 404 gdy brak).</summary>
public sealed class SetPluginEnabledEndpoint(PluginDescriptorService service)
    : Endpoint<SetEnabledRequest, PluginResponse>
{
    public override void Configure()
    {
        Patch("/api/plugins/{pluginId}/enabled");
        Policies(AuthPolicies.PluginManagement);
    }

    public override async Task HandleAsync(SetEnabledRequest req, CancellationToken ct)
    {
        var plugin = await service.SetEnabledAsync(Route<string>("pluginId")!, req.Enabled, ct);
        await Send.OkAsync(PluginResponse.From(plugin), ct);
    }
}
