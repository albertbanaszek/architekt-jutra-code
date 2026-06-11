using Aj.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Aj.Api.Users;

/// <summary>
/// Uwierzytelnianie użytkownika — odpowiednik Javowego CustomUserDetailsService +
/// AuthenticationManager. Lookup po username (z permissions), weryfikacja hasła BCrypt.
/// </summary>
public sealed class UserService(AjDbContext db)
{
    public sealed record AuthenticatedUser(string Username, IReadOnlyCollection<string> Permissions);

    /// <summary>
    /// Zwraca usera z uprawnieniami, gdy username istnieje i hasło pasuje (BCrypt); inaczej null.
    /// </summary>
    public async Task<AuthenticatedUser?> AuthenticateAsync(string username, string password, CancellationToken ct)
    {
        var user = await db.Users
            .AsNoTracking()
            .Include(u => u.Permissions)
            .FirstOrDefaultAsync(u => u.Username == username, ct);

        if (user is null || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            return null;

        var permissions = user.Permissions.Select(p => p.Permission.ToString()).ToHashSet();
        return new AuthenticatedUser(user.Username, permissions);
    }
}
