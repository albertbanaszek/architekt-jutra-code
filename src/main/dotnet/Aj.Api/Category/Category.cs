using Aj.Api.Core;
using Aj.Api.Products;

namespace Aj.Api.Categories;

/// <summary>Encja kategorii — tabela "categories".</summary>
public sealed class Category : BaseEntity
{
    public string Name { get; set; } = null!;
    public string? Description { get; set; }

    public ICollection<Product> Products { get; set; } = new List<Product>();
}

