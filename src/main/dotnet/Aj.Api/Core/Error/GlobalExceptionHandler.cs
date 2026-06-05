using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;

namespace Aj.Api.Core.Error;

// LocalDateTimeJsonConverter jest w Aj.Api.Core (namespace nadrzędny — widoczny bez using).

/// <summary>
/// Centralna obsługa wyjątków → ErrorResponse (odpowiednik @RestControllerAdvice w Javie).
/// Mapowanie: EntityNotFound→404, BusinessConflict→409, reszta→500.
/// Błędy walidacji (400 + fieldErrors) obsługuje FastEndpoints osobno (patrz Program.cs).
/// </summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext ctx, Exception ex, CancellationToken ct)
    {
        var (status, message) = ex switch
        {
            EntityNotFoundException => (StatusCodes.Status404NotFound, ex.Message),
            BusinessConflictException => (StatusCodes.Status409Conflict, ex.Message),
            // ArgumentException → 400 (odpowiednik Javowego IllegalArgumentException w GlobalExceptionHandler).
            ArgumentException => (StatusCodes.Status400BadRequest, ex.Message),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred")
        };

        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(ex, "Unexpected error");

        var body = new ErrorResponse(
            status,
            ReasonPhrase(status),
            message,
            null,
            DateTime.Now); // czas lokalny — jak Java LocalDateTime.now() w ErrorResponse

        ctx.Response.StatusCode = status;
        ctx.Response.ContentType = "application/json";
        await ctx.Response.WriteAsync(
            JsonSerializer.Serialize(body, JsonOpts), ct);
        return true;
    }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new LocalDateTimeJsonConverter() }
    };

    private static string ReasonPhrase(int status) => status switch
    {
        404 => "Not Found",
        409 => "Conflict",
        400 => "Bad Request",
        _ => "Internal Server Error"
    };
}
