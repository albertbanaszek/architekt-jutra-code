namespace Aj.Api.Categories;

/// <summary>DTO odpowiedzi kategorii — kształt zgodny z Javowym CategoryResponse (camelCase).</summary>
public sealed record CategoryResponse(
    long Id,
    string Name,
    string? Description,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static CategoryResponse From(Category c) =>
        new(c.Id, c.Name, c.Description, c.CreatedAt, c.UpdatedAt);
}
