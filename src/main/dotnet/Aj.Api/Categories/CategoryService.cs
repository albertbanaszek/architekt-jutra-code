using Aj.Api.Core.Error;
using Aj.Api.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Aj.Api.Categories;

/// <summary>Logika kategorii — odpowiednik Javowego CategoryService.</summary>
public sealed class CategoryService(AjDbContext db)
{
    public async Task<List<CategoryResponse>> FindAllAsync(CancellationToken ct)
    {
        var categories = await db.Categories
            .AsNoTracking()
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync(ct);
        return categories.Select(CategoryResponse.From).ToList();
    }

    public async Task<CategoryResponse> FindByIdAsync(long id, CancellationToken ct)
    {
        var category = await db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new EntityNotFoundException("Category", id);
        return CategoryResponse.From(category);
    }

    public async Task<CategoryResponse> CreateAsync(CreateCategoryRequest req, CancellationToken ct)
    {
        var category = new Category { Name = req.Name, Description = req.Description };
        db.Categories.Add(category);
        await db.SaveChangesAsync(ct);
        return CategoryResponse.From(category);
    }

    public async Task<CategoryResponse> UpdateAsync(long id, UpdateCategoryRequest req, CancellationToken ct)
    {
        var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new EntityNotFoundException("Category", id);
        category.Name = req.Name;
        category.Description = req.Description;
        await db.SaveChangesAsync(ct);
        return CategoryResponse.From(category);
    }

    public async Task DeleteAsync(long id, CancellationToken ct)
    {
        var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new EntityNotFoundException("Category", id);

        db.Categories.Remove(category);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
               { SqlState: "23503" or "23001" })
        {
            // 23503 = foreign_key_violation, 23001 = restrict_violation (DeleteBehavior.Restrict).
            // Kategoria ma produkty — jak DataIntegrityViolation w Javie → 409.
            throw new CategoryHasProductsException(id);
        }
    }
}
