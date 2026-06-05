namespace Aj.Api.Core;

/// <summary>
/// Wspólna baza encji — odpowiednik Javowego BaseEntity (@MappedSuperclass).
/// id z sekwencji, createdAt (ustawiane przy insert), updatedAt (concurrency token + audyt).
/// Mapowanie sekwencji/tokenu konfigurowane per encja w AjDbContext.
/// </summary>
public abstract class BaseEntity
{
    public long Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
