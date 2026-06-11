using System.Text.Json;

namespace Aj.Api.Core.Error;

/// <summary>
/// Współdzielone opcje serializacji ErrorResponse (camelCase + daty bez sufiksu Z, jak Java).
/// Używane wszędzie, gdzie błąd wysyłany jest poza standardowym serializerem FastEndpoints
/// (GlobalExceptionHandler, login 401) — by kształt i format daty był identyczny.
/// </summary>
public static class ErrorJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new LocalDateTimeJsonConverter() }
    };
}
