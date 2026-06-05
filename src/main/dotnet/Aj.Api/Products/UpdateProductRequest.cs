using FastEndpoints;
using FluentValidation;

namespace Aj.Api.Products;

/// <summary>Żądanie aktualizacji produktu. Id wiązane ze ścieżki w endpoincie.</summary>
public sealed record UpdateProductRequest(
    string Name,
    string? Description,
    string? PhotoUrl,
    decimal Price,
    string Sku,
    long CategoryId);

public sealed class UpdateProductRequestValidator : Validator<UpdateProductRequest>
{
    public UpdateProductRequestValidator()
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
