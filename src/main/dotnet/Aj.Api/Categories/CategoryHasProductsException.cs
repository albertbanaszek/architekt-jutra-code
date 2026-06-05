using Aj.Api.Core.Error;

namespace Aj.Api.Categories;

/// <summary>Próba usunięcia kategorii z produktami → 409. Jak w Javie.</summary>
public sealed class CategoryHasProductsException(long categoryId)
    : BusinessConflictException(
        $"Category with id {categoryId} cannot be deleted because it has associated products");
