using Aj.Api.Categories;
using Aj.Api.Core;

namespace Aj.Api.Products;

/// <summary>Encja produktu — tabela "products". pluginData to kolumna JSONB.</summary>
public sealed class Product : BaseEntity
{
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public string? PhotoUrl { get; set; }
    public decimal Price { get; set; }
    public string Sku { get; set; } = null!;

    public long CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    /// <summary>JSONB: dane wtyczek namespace'owane per pluginId (np. {"box-size": {...}}).</summary>
    public Dictionary<string, object>? PluginData { get; set; }
}
