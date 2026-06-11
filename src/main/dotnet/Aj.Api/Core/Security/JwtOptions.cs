namespace Aj.Api.Core.Security;

/// <summary>
/// Konfiguracja JWT (sekcja "App:Jwt" — odpowiednik app.jwt.* z application.properties).
/// Secret jest Base64; dekodowany do bajtów klucza HMAC (jak Java Base64.getDecoder()).
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "App:Jwt";

    public string Secret { get; set; } = null!;
    public long ExpirationMs { get; set; }
}
