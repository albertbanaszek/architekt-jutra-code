using System.Text.Json;
using Aj.Api.Core.Error;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Aj.Api.Core.Security;

/// <summary>
/// Konfiguracja uwierzytelniania (JWT bearer) i autoryzacji (policy z uprawnień).
/// Odpowiednik Javowego SecurityConfiguration: walidacja tokenu, policy READ/EDIT/
/// PLUGIN_MANAGEMENT, 401/403 w kształcie ErrorResponse.
/// </summary>
public static class AuthSetup
{
    public static IServiceCollection AddAjAuthentication(this IServiceCollection services, IConfiguration config)
    {
        var jwt = config.GetSection(JwtOptions.SectionName).Get<JwtOptions>()!;
        var key = new SymmetricSecurityKey(Convert.FromBase64String(jwt.Secret));

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // KLUCZOWE: bez tego .NET przemapowałby "sub"/"permissions" na długie URI WS-*
                // i RequireClaim("permissions", ...) nie zadziałałby. Czytamy claimy 1:1 jak Java.
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = key,
                    ValidateIssuer = false,
                    ValidateAudience = false,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero,
                    // Claim "permissions" jest rolą dla potrzeb autoryzacji opartej na policy.
                    RoleClaimType = AuthPolicies.PermissionsClaim,
                };

                // 401 (brak/zły token) i 403 (brak uprawnienia) → ErrorResponse (kontrakt = Java).
                options.Events = new JwtBearerEvents
                {
                    OnChallenge = async ctx =>
                    {
                        ctx.HandleResponse(); // nie wysyłaj domyślnego nagłówka WWW-Authenticate
                        await WriteError(ctx.Response, 401, "Unauthorized", "Authentication required");
                    },
                    OnForbidden = ctx =>
                        WriteError(ctx.Response, 403, "Forbidden", "Access denied"),
                };
            });

        services.AddAuthorization(options =>
        {
            options.AddPolicy(AuthPolicies.Read,
                p => p.RequireClaim(AuthPolicies.PermissionsClaim, AuthPolicies.Read));
            options.AddPolicy(AuthPolicies.Edit,
                p => p.RequireClaim(AuthPolicies.PermissionsClaim, AuthPolicies.Edit));
            options.AddPolicy(AuthPolicies.PluginManagement,
                p => p.RequireClaim(AuthPolicies.PermissionsClaim, AuthPolicies.PluginManagement));
        });

        return services;
    }

    private static async Task WriteError(HttpResponse response, int status, string error, string message)
    {
        if (response.HasStarted) return;
        var body = new ErrorResponse(status, error, message, null, DateTime.Now);
        response.StatusCode = status;
        response.ContentType = "application/json";
        await response.WriteAsync(JsonSerializer.Serialize(body, ErrorJson.Options));
    }
}
