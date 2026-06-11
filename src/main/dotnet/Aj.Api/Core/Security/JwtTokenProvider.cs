using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Aj.Api.Core.Security;

/// <summary>
/// Generacja i walidacja tokenów JWT (HS256) — odpowiednik Javowego JwtTokenProvider.
/// Token: sub=username, claim "permissions"=lista stringów, iat, exp. Klucz HMAC z
/// Base64-dekodowanego sekretu (jak Java Keys.hmacShaKeyFor(Base64.decode(secret))).
/// </summary>
public sealed class JwtTokenProvider
{
    private readonly SymmetricSecurityKey _key;
    private readonly long _expirationMs;

    public JwtTokenProvider(IOptions<JwtOptions> options)
    {
        var opt = options.Value;
        _key = new SymmetricSecurityKey(Convert.FromBase64String(opt.Secret));
        _expirationMs = opt.ExpirationMs;
    }

    public sealed record ParsedToken(string Username, IReadOnlySet<string> Permissions);

    public string GenerateToken(string username, IReadOnlyCollection<string> permissions)
    {
        var now = DateTime.UtcNow;
        var handler = new JsonWebTokenHandler();
        var descriptor = new SecurityTokenDescriptor
        {
            // sub przez Claim — JsonWebTokenHandler inaczej przemapowałby Subject na ClaimTypes URI.
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = username,
                ["permissions"] = permissions.ToList(),
            },
            IssuedAt = now,
            Expires = now.AddMilliseconds(_expirationMs),
            SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256),
        };
        return handler.CreateToken(descriptor);
    }

    /// <summary>
    /// Waliduje podpis i ważność, zwraca dane z tokenu — albo null, gdy token niepoprawny/wygasły.
    /// </summary>
    public async Task<ParsedToken?> ParseTokenAsync(string token)
    {
        var handler = new JsonWebTokenHandler();
        var result = await handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = _key,
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
        });

        if (!result.IsValid)
            return null;

        var username = result.ClaimsIdentity.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                       ?? result.ClaimsIdentity.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (username is null)
            return null;

        var permissions = result.ClaimsIdentity.FindAll("permissions")
            .Select(c => c.Value)
            .ToHashSet();

        return new ParsedToken(username, permissions);
    }
}
