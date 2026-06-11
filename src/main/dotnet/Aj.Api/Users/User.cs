using Aj.Api.Core;

namespace Aj.Api.Users;

/// <summary>
/// Encja użytkownika — tabela "users". Hasło jako hash BCrypt (password_hash VARCHAR(72)).
/// Uprawnienia w osobnej tabeli user_permissions (@ElementCollection w Javie).
/// </summary>
public sealed class User : BaseEntity
{
    public string Username { get; set; } = null!;
    public string PasswordHash { get; set; } = null!;

    public ICollection<UserPermission> Permissions { get; set; } = new HashSet<UserPermission>();
}

/// <summary>
/// Pojedynczy wpis uprawnienia użytkownika — wiersz tabeli user_permissions.
/// Odpowiednik elementu @ElementCollection&lt;Permission&gt; w Javie; w EF jako owned entity
/// (kolekcja wartości należąca do User, własna tabela z PK (user_id, permission)).
/// </summary>
public sealed class UserPermission
{
    public Permission Permission { get; set; }
}
