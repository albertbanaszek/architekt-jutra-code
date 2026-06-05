using FastEndpoints;
using FluentValidation;

namespace Aj.Api.Categories;

/// <summary>Żądanie aktualizacji kategorii. Id wiązane ze ścieżki w endpoincie.</summary>
public sealed record UpdateCategoryRequest(string Name, string? Description);

public sealed class UpdateCategoryRequestValidator : Validator<UpdateCategoryRequest>
{
    public UpdateCategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("must not be blank").MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(500);
    }
}
