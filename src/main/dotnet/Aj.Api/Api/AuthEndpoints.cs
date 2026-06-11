using System.Text.Json;
using Aj.Api.Core.Error;
using Aj.Api.Core.Security;
using Aj.Api.Users;
using FastEndpoints;
using ErrorResponse = Aj.Api.Core.Error.ErrorResponse;

namespace Aj.Api.Api;

/// <summary>
/// POST /api/auth/login — uwierzytelnia i zwraca JWT. Odpowiednik Javowego AuthController.
/// 200 {token} przy poprawnych danych; 401 ErrorResponse przy złych (jak BadCredentials w Javie).
/// Publiczny (AllowAnonymous) — to brama do uzyskania tokenu.
/// </summary>
public sealed class LoginEndpoint(UserService users, JwtTokenProvider jwt)
    : Endpoint<LoginRequest, LoginResponse>
{
    public override void Configure()
    {
        Post("/api/auth/login");
        AllowAnonymous();
    }

    public override async Task HandleAsync(LoginRequest req, CancellationToken ct)
    {
        var user = await users.AuthenticateAsync(req.Username, req.Password, ct);
        if (user is null)
        {
            // Jawny 401 ErrorResponse (jak BadCredentialsException w Javowym AuthController).
            // Przez HttpContext.Response z ErrorJson.Options — kształt/daty zgodne z resztą błędów.
            var error = new ErrorResponse(
                401, "Unauthorized", "Invalid username or password", null, DateTime.Now);
            HttpContext.Response.StatusCode = 401;
            HttpContext.Response.ContentType = "application/json";
            await HttpContext.Response.WriteAsync(
                JsonSerializer.Serialize(error, ErrorJson.Options), ct);
            return;
        }

        var token = jwt.GenerateToken(user.Username, user.Permissions);
        await Send.OkAsync(new LoginResponse(token), ct);
    }
}
