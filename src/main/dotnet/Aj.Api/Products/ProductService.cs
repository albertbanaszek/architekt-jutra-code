using Aj.Api.Categories;
using Aj.Api.Core.Error;
using Aj.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Aj.Api.Products;

/// <summary>
/// CRUD produktów — odpowiednik Javowego ProductService.
/// Odczyty listy (findAll z filtrami) deleguje do DbProductQueryService (Dapper).
/// </summary>
public sealed class ProductService(AjDbContext db, DbProductQueryService queryService)
{
    public Task<List<ProductResponse>> FindAllAsync(
        long? categoryId, string? search, string? sort, List<string>? pluginFilters, CancellationToken ct)
        => queryService.FindAllAsync(categoryId, search, sort, pluginFilters, ct);

    public async Task<ProductResponse> FindByIdAsync(long id, CancellationToken ct)
    {
        var product = await db.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new EntityNotFoundException("Product", id);
        return ProductResponse.From(product);
    }

    public async Task<ProductResponse> CreateAsync(CreateProductRequest req, CancellationToken ct)
    {
        var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == req.CategoryId, ct)
            ?? throw new EntityNotFoundException("Category", req.CategoryId);

        var product = new Product
        {
            Name = req.Name,
            Description = req.Description,
            PhotoUrl = req.PhotoUrl,
            Price = req.Price,
            Sku = req.Sku,
            Category = category
        };
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);
        return ProductResponse.From(product);
    }

    public async Task<ProductResponse> UpdateAsync(long id, UpdateProductRequest req, CancellationToken ct)
    {
        var product = await db.Products
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new EntityNotFoundException("Product", id);

        var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == req.CategoryId, ct)
            ?? throw new EntityNotFoundException("Category", req.CategoryId);

        product.Name = req.Name;
        product.Description = req.Description;
        product.PhotoUrl = req.PhotoUrl;
        product.Price = req.Price;
        product.Sku = req.Sku;
        product.Category = category;
        await db.SaveChangesAsync(ct);
        return ProductResponse.From(product);
    }

    public async Task DeleteAsync(long id, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new EntityNotFoundException("Product", id);
        db.Products.Remove(product);
        await db.SaveChangesAsync(ct);
    }
}
