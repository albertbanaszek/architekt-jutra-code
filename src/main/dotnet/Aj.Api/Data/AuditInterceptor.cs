using Aj.Api.Core;
using Aj.Api.Core.Plugin;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Aj.Api.Data;

/// <summary>
/// Ustawia created_at (przy insercie) i updated_at (przy insercie i update) — odpowiednik
/// Javowych @CreatedDate i @Version. updated_at jest też concurrency tokenem (patrz DbContext).
/// Obsługuje BaseEntity (categories, products, plugin_objects) i PluginDescriptor (PK string).
/// </summary>
public sealed class AuditInterceptor : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
    {
        Apply(eventData.Context);
        return base.SavingChangesAsync(eventData, result, ct);
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        Apply(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    private static void Apply(DbContext? ctx)
    {
        if (ctx is null) return;
        // Czas LOKALNY hosta — dokładny odpowiednik Java LocalDateTime.now() (Java = źródło prawdy).
        // Kolumna to "timestamp without time zone"; Kind=Unspecified, by Npgsql nie konwertował stref.
        var now = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);

        foreach (var entry in ctx.ChangeTracker.Entries())
        {
            if (entry.Entity is BaseEntity or PluginDescriptor)
            {
                if (entry.State == EntityState.Added)
                {
                    entry.CurrentValues["CreatedAt"] = now;
                    entry.CurrentValues["UpdatedAt"] = now;
                }
                else if (entry.State == EntityState.Modified)
                {
                    entry.CurrentValues["UpdatedAt"] = now;
                }
            }
        }
    }
}
