using Aj.Api.Categories;

namespace Aj.Api.Products;

/// <summary>
/// DTO odpowiedzi produktu — kształt zgodny z Javowym ProductResponse (camelCase).
/// Zawiera zagnieżdżoną kategorię i pluginData (JSONB).
/// </summary>
public sealed record ProductResponse(
    long Id,
    string Name,
    string? Description,
    string? PhotoUrl,
    decimal Price,
    string Sku,
    CategoryResponse Category,
    Dictionary<string, object>? PluginData,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static ProductResponse From(Product p) =>
        new(p.Id, p.Name, p.Description, p.PhotoUrl, p.Price, p.Sku,
            CategoryResponse.From(p.Category), p.PluginData, p.CreatedAt, p.UpdatedAt);
}
