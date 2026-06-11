using Aj.Api.Core.Security;
using FastEndpoints;

namespace Aj.Api.Categories;

// REPR: jedna klasa = jeden endpoint. Odpowiednik metod CategoryController w Javie.
// Ścieżki i kody (200/201/204) zgodne z kontraktem (openapi.yaml).

/// <summary>GET /api/categories — lista (sort createdAt DESC).</summary>
public sealed class ListCategoriesEndpoint(CategoryService service)
    : EndpointWithoutRequest<List<CategoryResponse>>
{
    public override void Configure()
    {
        Get("/api/categories");
        Policies(AuthPolicies.Read);
    }

    public override async Task HandleAsync(CancellationToken ct)
        => await Send.OkAsync(await service.FindAllAsync(ct), ct);
}

/// <summary>GET /api/categories/{id} — pojedyncza (404 gdy brak).</summary>
public sealed class GetCategoryEndpoint(CategoryService service)
    : EndpointWithoutRequest<CategoryResponse>
{
    public override void Configure()
    {
        Get("/api/categories/{id}");
        Policies(AuthPolicies.Read);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var id = Route<long>("id");
        await Send.OkAsync(await service.FindByIdAsync(id, ct), ct);
    }
}

/// <summary>POST /api/categories — utworzenie (201).</summary>
public sealed class CreateCategoryEndpoint(CategoryService service)
    : Endpoint<CreateCategoryRequest, CategoryResponse>
{
    public override void Configure()
    {
        Post("/api/categories");
        Policies(AuthPolicies.Edit);
    }

    public override async Task HandleAsync(CreateCategoryRequest req, CancellationToken ct)
    {
        var created = await service.CreateAsync(req, ct);
        await Send.CreatedAtAsync<GetCategoryEndpoint>(
            new { id = created.Id }, created, cancellation: ct);
    }
}

/// <summary>PUT /api/categories/{id} — aktualizacja (200, 404 gdy brak).</summary>
public sealed class UpdateCategoryEndpoint(CategoryService service)
    : Endpoint<UpdateCategoryRequest, CategoryResponse>
{
    public override void Configure()
    {
        Put("/api/categories/{id}");
        Policies(AuthPolicies.Edit);
    }

    public override async Task HandleAsync(UpdateCategoryRequest req, CancellationToken ct)
    {
        var id = Route<long>("id");
        await Send.OkAsync(await service.UpdateAsync(id, req, ct), ct);
    }
}

/// <summary>DELETE /api/categories/{id} — usunięcie (204, 404 gdy brak, 409 gdy ma produkty).</summary>
public sealed class DeleteCategoryEndpoint(CategoryService service)
    : EndpointWithoutRequest
{
    public override void Configure()
    {
        Delete("/api/categories/{id}");
        Policies(AuthPolicies.Edit);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var id = Route<long>("id");
        await service.DeleteAsync(id, ct);
        await Send.NoContentAsync(ct);
    }
}
