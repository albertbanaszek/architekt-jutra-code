namespace Aj.Api.Api;

/// <summary>Odpowiedź logowania — token JWT (camelCase: "token" w JSON).</summary>
public sealed record LoginResponse(string Token);
