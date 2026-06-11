using FastEndpoints;
using FluentValidation;

namespace Aj.Api.Api;

/// <summary>Żądanie logowania. Walidacja = Javowe @NotBlank.</summary>
public sealed record LoginRequest(string Username, string Password);

public sealed class LoginRequestValidator : Validator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Username).NotEmpty().WithMessage("must not be blank");
        RuleFor(x => x.Password).NotEmpty().WithMessage("must not be blank");
    }
}
