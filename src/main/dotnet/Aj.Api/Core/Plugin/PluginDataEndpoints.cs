using Aj.Api.Core.Security;
using FastEndpoints;

namespace Aj.Api.Core.Plugin;

// Dane wtyczki per produkt: /api/plugins/{pluginId}/products/{productId}/data
// Odpowiednik PluginDataController w Javie.

/// <summary>GET .../data — zwraca dane wtyczki na produkcie (pusty obiekt gdy brak).</summary>
public sealed class GetPluginDataEndpoint(PluginDataService service)
    : EndpointWithoutRequest<Dictionary<string, object>>
{
    public override void Configure()
    {
        Get("/api/plugins/{pluginId}/products/{productId}/data");
        Policies(AuthPolicies.Read);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var data = await service.GetDataAsync(
            Route<string>("pluginId")!, Route<long>("productId"), ct);
        await Send.OkAsync(data, ct);
    }
}

/// <summary>PUT .../data — zapisuje dane (replace węzła), zwraca echo zapisanego JSON-a.</summary>
public sealed class SetPluginDataEndpoint(PluginDataService service)
    : Endpoint<Dictionary<string, object>, Dictionary<string, object>>
{
    public override void Configure()
    {
        Put("/api/plugins/{pluginId}/products/{productId}/data");
        Policies(AuthPolicies.Edit);
    }

    public override async Task HandleAsync(Dictionary<string, object> data, CancellationToken ct)
    {
        await service.SetDataAsync(
            Route<string>("pluginId")!, Route<long>("productId"), data, ct);
        await Send.OkAsync(data, ct);
    }
}

/// <summary>DELETE .../data — usuwa dane wtyczki z produktu (204).</summary>
public sealed class RemovePluginDataEndpoint(PluginDataService service)
    : EndpointWithoutRequest
{
    public override void Configure()
    {
        Delete("/api/plugins/{pluginId}/products/{productId}/data");
        Policies(AuthPolicies.Edit);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        await service.RemoveDataAsync(
            Route<string>("pluginId")!, Route<long>("productId"), ct);
        await Send.NoContentAsync(ct);
    }
}
