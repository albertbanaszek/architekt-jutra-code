namespace Aj.Api.Core.Error;

/// <summary>
/// Kształt odpowiedzi błędu — zgodny z Javowym ErrorResponse (część kontraktu).
/// fieldErrors wypełniane tylko dla błędów walidacji (400), inaczej null.
/// </summary>
public sealed record ErrorResponse(
    int Status,
    string Error,
    string Message,
    Dictionary<string, string>? FieldErrors,
    DateTime Timestamp);
