using FastEndpoints;
using FluentValidation;

namespace Aj.Api.Categories;

/// <summary>Żądanie utworzenia kategorii. Walidacja = Javowe @NotBlank @Size.</summary>
public sealed record CreateCategoryRequest(string Name, string? Description);

public sealed class CreateCategoryRequestValidator : Validator<CreateCategoryRequest>
{
    public CreateCategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("must not be blank").MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(500);
    }
}
