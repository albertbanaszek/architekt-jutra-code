namespace Aj.Api.Core.Plugin;

/// <summary>Żądanie włączenia/wyłączenia wtyczki (PATCH /enabled).</summary>
public sealed record SetEnabledRequest(bool Enabled);
