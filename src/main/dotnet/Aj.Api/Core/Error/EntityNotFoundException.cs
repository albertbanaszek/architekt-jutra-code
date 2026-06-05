namespace Aj.Api.Core.Error;

/// <summary>Zasób nie istnieje → 404. Odpowiednik Javowego EntityNotFoundException.</summary>
public sealed class EntityNotFoundException : Exception
{
    public EntityNotFoundException(string entityType, long id)
        : base($"{entityType} with id {id} not found") { }

    public EntityNotFoundException(string entityType, string id)
        : base($"{entityType} with id {id} not found") { }
}
