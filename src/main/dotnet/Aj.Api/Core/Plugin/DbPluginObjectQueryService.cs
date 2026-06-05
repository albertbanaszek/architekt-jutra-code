using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;

namespace Aj.Api.Core.Plugin;

/// <summary>
/// Zapytania odczytowe obiektów wtyczek z filtrowaniem JSONB — odpowiednik Javowego
/// DbPluginObjectQueryService (jOOQ). Dapper + ręczny SQL z parametrami.
///
/// BEZPIECZEŃSTWO: jsonPath trafia do treści SQL (ścieżka JSON) — walidowany regexem.
/// Wartości porównań ZAWSZE jako parametry. (Format filtra bez pluginId: data->>'path'.)
/// </summary>
public sealed partial class DbPluginObjectQueryService(NpgsqlDataSource dataSource)
{
    [GeneratedRegex("^[a-zA-Z0-9_.-]+$")]
    private static partial Regex SafeIdentifier();

    public async Task<List<PluginObjectResponse>> FindByFilterAsync(
        string pluginId, string? objectType, EntityType? entityType, long? entityId,
        string? filter, int limit, CancellationToken ct)
    {
        var where = new List<string> { "plugin_id = @pluginId" };
        var parameters = new DynamicParameters();
        parameters.Add("pluginId", pluginId);

        if (objectType is not null)
        {
            where.Add("object_type = @objectType");
            parameters.Add("objectType", objectType);
        }
        if (entityType is not null)
        {
            where.Add("entity_type = @entityType");
            parameters.Add("entityType", entityType.ToString());
        }
        if (entityId is not null)
        {
            where.Add("entity_id = @entityId");
            parameters.Add("entityId", entityId);
        }
        if (filter is not null)
            where.Add(BuildFilter(filter, parameters));

        parameters.Add("limit", limit);

        var sql = $"""
            SELECT id, plugin_id, object_type, object_id, data,
                   entity_type, entity_id, created_at, updated_at
            FROM plugin_objects
            WHERE {string.Join(" AND ", where)}
            LIMIT @limit
            """;

        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync(new CommandDefinition(sql, parameters, cancellationToken: ct));

        var result = new List<PluginObjectResponse>();
        foreach (var r in rows)
        {
            Dictionary<string, object> data = new();
            if (r.data is string json && !string.IsNullOrEmpty(json))
                data = JsonSerializer.Deserialize<Dictionary<string, object>>(json) ?? new();

            EntityType? et = null;
            if (r.entity_type is string ets && Enum.TryParse<EntityType>(ets, out var parsed))
                et = parsed;

            result.Add(new PluginObjectResponse(
                (long)r.id, (string)r.plugin_id, (string)r.object_type, (string)r.object_id,
                data, et, (long?)r.entity_id, (DateTime)r.created_at, (DateTime)r.updated_at));
        }
        return result;
    }

    /// <summary>
    /// Filtr obiektu: {jsonPath}:{operator}:{value}. Operatory: eq, gt, lt, exists, bool.
    /// jsonPath walidowany regexem (idzie do treści SQL); wartości jako parametry.
    /// </summary>
    private static string BuildFilter(string filter, DynamicParameters parameters)
    {
        var parts = filter.Split(':', 3);
        if (parts.Length < 2)
            throw new ArgumentException("Invalid filter format. Expected: {jsonPath}:{operator}:{value}");

        var jsonPath = parts[0];
        var op = parts[1];
        var val = parts.Length > 2 ? parts[2] : null;

        if (!SafeIdentifier().IsMatch(jsonPath))
            throw new ArgumentException(
                "Invalid jsonPath: must contain only alphanumeric characters, underscores, dots, or hyphens");
        if (op is not ("eq" or "gt" or "lt" or "exists" or "bool"))
            throw new ArgumentException(
                $"Unsupported operator: {op}. Supported: eq, gt, lt, exists, bool");
        if (val is null && op != "exists")
            throw new ArgumentException($"Operator '{op}' requires a value");

        var extract = $"data->>'{jsonPath}'";

        switch (op)
        {
            case "eq":
                parameters.Add("f_val", val);
                return $"{extract} = @f_val";
            case "gt":
                if (!double.TryParse(val, System.Globalization.CultureInfo.InvariantCulture, out var gtv))
                    throw new ArgumentException($"Value must be numeric for 'gt' operator: {val}");
                parameters.Add("f_val", gtv);
                return $"({extract})::double precision > @f_val";
            case "lt":
                if (!double.TryParse(val, System.Globalization.CultureInfo.InvariantCulture, out var ltv))
                    throw new ArgumentException($"Value must be numeric for 'lt' operator: {val}");
                parameters.Add("f_val", ltv);
                return $"({extract})::double precision < @f_val";
            case "exists":
                parameters.Add("f_path", jsonPath);
                return "jsonb_exists(data, @f_path)";
            case "bool":
                parameters.Add("f_val", string.Equals(val, "true", StringComparison.OrdinalIgnoreCase));
                return $"({extract})::boolean = @f_val";
            default:
                throw new ArgumentException($"Unsupported operator: {op}");
        }
    }
}
