using Aj.Api.Core.Security;
using FastEndpoints;

namespace Aj.Api.Products;

// REPR: jedna klasa = jeden endpoint. Odpowiednik metod ProductController w Javie.

/// <summary>Parametry zapytania listy produktów (query string).</summary>
public sealed class ListProductsRequest
{
    [QueryParam] public long? Category { get; set; }
    [QueryParam] public string? Search { get; set; }
    [QueryParam] public string? Sort { get; set; }
    [QueryParam] public List<string>? PluginFilter { get; set; }
}

/// <summary>GET /api/products — lista z filtrami (category, search, sort, pluginFilter[]).</summary>
public sealed class ListProductsEndpoint(ProductService service)
    : Endpoint<ListProductsRequest, List<ProductResponse>>
{
    public override void Configure()
    {
        Get("/api/products");
        Policies(AuthPolicies.Read);
    }

    public override async Task HandleAsync(ListProductsRequest req, CancellationToken ct)
    {
        var result = await service.FindAllAsync(req.Category, req.Search, req.Sort, req.PluginFilter, ct);
        await Send.OkAsync(result, ct);
    }
}

/// <summary>GET /api/products/{id} — pojedynczy (404 gdy brak).</summary>
public sealed class GetProductEndpoint(ProductService service)
    : EndpointWithoutRequest<ProductResponse>
{
    public override void Configure()
    {
        Get("/api/products/{id}");
        Policies(AuthPolicies.Read);
    }

    public override async Task HandleAsync(CancellationToken ct)
        => await Send.OkAsync(await service.FindByIdAsync(Route<long>("id"), ct), ct);
}

/// <summary>POST /api/products — utworzenie (201).</summary>
public sealed class CreateProductEndpoint(ProductService service)
    : Endpoint<CreateProductRequest, ProductResponse>
{
    public override void Configure()
    {
        Post("/api/products");
        Policies(AuthPolicies.Edit);
    }

    public override async Task HandleAsync(CreateProductRequest req, CancellationToken ct)
    {
        var created = await service.CreateAsync(req, ct);
        await Send.CreatedAtAsync<GetProductEndpoint>(new { id = created.Id }, created, cancellation: ct);
    }
}

/// <summary>PUT /api/products/{id} — aktualizacja (200, 404 gdy brak).</summary>
public sealed class UpdateProductEndpoint(ProductService service)
    : Endpoint<UpdateProductRequest, ProductResponse>
{
    public override void Configure()
    {
        Put("/api/products/{id}");
        Policies(AuthPolicies.Edit);
    }

    public override async Task HandleAsync(UpdateProductRequest req, CancellationToken ct)
        => await Send.OkAsync(await service.UpdateAsync(Route<long>("id"), req, ct), ct);
}

/// <summary>DELETE /api/products/{id} — usunięcie (204, 404 gdy brak).</summary>
public sealed class DeleteProductEndpoint(ProductService service)
    : EndpointWithoutRequest
{
    public override void Configure()
    {
        Delete("/api/products/{id}");
        Policies(AuthPolicies.Edit);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        await service.DeleteAsync(Route<long>("id"), ct);
        await Send.NoContentAsync(ct);
    }
}
