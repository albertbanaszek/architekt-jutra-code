namespace Aj.Api.Core.Security;

/// <summary>
/// Nazwy policy autoryzacji = uprawnienia z tokenu (claim "permissions").
/// Odpowiednik Javowych hasAuthority("PERMISSION_READ") itd. w SecurityConfiguration.
/// Wartości równe nazwom Permission (READ/EDIT/PLUGIN_MANAGEMENT) — claim niesie gołe nazwy.
/// </summary>
public static class AuthPolicies
{
    public const string Read = "READ";
    public const string Edit = "EDIT";
    public const string PluginManagement = "PLUGIN_MANAGEMENT";

    /// <summary>Nazwa claimu w tokenie niosącego listę uprawnień.</summary>
    public const string PermissionsClaim = "permissions";
}
