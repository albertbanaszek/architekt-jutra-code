using FastEndpoints;
using FluentValidation;

namespace Aj.Api.Products;

/// <summary>Żądanie utworzenia produktu. Walidacja = Javowe adnotacje.</summary>
public sealed record CreateProductRequest(
    string Name,
    string? Description,
    string? PhotoUrl,
    decimal Price,
    string Sku,
    long CategoryId);

public sealed class CreateProductRequestValidator : Validator<CreateProductRequest>
{
    public CreateProductRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("must not be blank").MaximumLength(255);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.PhotoUrl).MaximumLength(500)
            .Matches("^https?://.*").WithMessage("Photo URL must start with http:// or https://")
            .When(x => !string.IsNullOrEmpty(x.PhotoUrl));
        RuleFor(x => x.Price).NotNull().GreaterThan(0);
        RuleFor(x => x.Sku).NotEmpty().WithMessage("must not be blank").MaximumLength(50);
        RuleFor(x => x.CategoryId).NotNull();
    }
}
