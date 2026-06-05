using System.Text.Json;
using System.Text.RegularExpressions;
using Aj.Api.Categories;
using Dapper;
using Npgsql;

namespace Aj.Api.Products;

/// <summary>
/// Zapytania odczytowe produktów z filtrowaniem JSONB — odpowiednik Javowego
/// DbProductQueryService (jOOQ). W .NET: Dapper + ręcznie budowany SQL z parametrami.
///
/// BEZPIECZEŃSTWO: pluginId/jsonPath trafiają do TREŚCI wyrażenia SQL (ścieżka JSON),
/// więc walidowane regexem ^[a-zA-Z0-9_.-]+$. Wartości porównań ZAWSZE jako parametry.
/// </summary>
public sealed partial class DbProductQueryService(NpgsqlDataSource dataSource)
{
    private static readonly HashSet<string> AllowedSortFields =
        new(["name", "price", "sku", "createdAt"]);

    [GeneratedRegex("^[a-zA-Z0-9_.-]+$")]
    private static partial Regex SafeIdentifier();

    public async Task<List<ProductResponse>> FindAllAsync(
        long? categoryId, string? search, string? sort, List<string>? pluginFilters, CancellationToken ct)
    {
        var where = new List<string>();
        var parameters = new DynamicParameters();
        var pIndex = 0;

        if (categoryId is not null)
        {
            where.Add("p.category_id = @categoryId");
            parameters.Add("categoryId", categoryId);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where.Add("p.name ILIKE @search");
            parameters.Add("search", "%" + search + "%");
        }
        if (pluginFilters is not null)
        {
            foreach (var filter in pluginFilters)
            {
                if (!string.IsNullOrWhiteSpace(filter))
                    where.Add(BuildPluginFilter(filter, parameters, ref pIndex));
            }
        }

        var whereSql = where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : "";
        var orderSql = BuildOrderBy(sort);

        var sql = $"""
            SELECT
                p.id, p.name, p.description, p.photo_url, p.price, p.sku,
                p.plugin_data, p.created_at, p.updated_at,
                c.id AS c_id, c.name AS c_name, c.description AS c_description,
                c.created_at AS c_created_at, c.updated_at AS c_updated_at
            FROM products p
            JOIN categories c ON p.category_id = c.id
            {whereSql}
            ORDER BY {orderSql}
            """;

        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync(new CommandDefinition(sql, parameters, cancellationToken: ct));

        var result = new List<ProductResponse>();
        foreach (var r in rows)
        {
            var category = new CategoryResponse(
                (long)r.c_id, (string)r.c_name, (string?)r.c_description,
                (DateTime)r.c_created_at, (DateTime)r.c_updated_at);

            Dictionary<string, object>? pluginData = null;
            if (r.plugin_data is string json && !string.IsNullOrEmpty(json))
                pluginData = JsonSerializer.Deserialize<Dictionary<string, object>>(json);

            result.Add(new ProductResponse(
                (long)r.id, (string)r.name, (string?)r.description, (string?)r.photo_url,
                (decimal)r.price, (string)r.sku, category, pluginData,
                (DateTime)r.created_at, (DateTime)r.updated_at));
        }
        return result;
    }

    private static string BuildOrderBy(string? sort)
    {
        if (string.IsNullOrWhiteSpace(sort))
            return "p.created_at DESC";

        var parts = sort.Split(',');
        var field = parts[0];
        var ascending = parts.Length < 2 || !string.Equals(parts[1], "desc", StringComparison.OrdinalIgnoreCase);

        if (!AllowedSortFields.Contains(field))
            return "p.created_at DESC";

        var column = field switch
        {
            "createdAt" => "p.created_at",
            "price" => "p.price",
            "name" => "p.name",
            "sku" => "p.sku",
            _ => "p.created_at"
        };
        return column + (ascending ? " ASC" : " DESC");
    }

    /// <summary>
    /// Filtr produktu: {pluginId}:{jsonPath}:{operator}:{value}. Operatory: eq, gt, lt, exists, bool.
    /// pluginId/jsonPath walidowane regexem (idą do treści SQL); wartości jako parametry.
    /// </summary>
    private static string BuildPluginFilter(string filter, DynamicParameters parameters, ref int pIndex)
    {
        var parts = filter.Split(':', 4);
        if (parts.Length < 3)
            throw new ArgumentException(
                "Invalid pluginFilter format. Expected: {pluginId}:{jsonPath}:{operator}:{value}");

        var pluginId = parts[0];
        var jsonPath = parts[1];
        var op = parts[2];
        var val = parts.Length > 3 ? parts[3] : null;

        if (!SafeIdentifier().IsMatch(pluginId))
            throw new ArgumentException(
                "Invalid pluginId: must contain only alphanumeric characters, underscores, dots, or hyphens");
        if (!SafeIdentifier().IsMatch(jsonPath))
            throw new ArgumentException(
                "Invalid jsonPath: must contain only alphanumeric characters, underscores, dots, or hyphens");
        if (op is not ("eq" or "gt" or "lt" or "exists" or "bool"))
            throw new ArgumentException(
                $"Unsupported operator: {op}. Supported: eq, gt, lt, exists, bool");
        if (val is null && op != "exists")
            throw new ArgumentException($"Operator '{op}' requires a value");

        // pluginId i jsonPath bezpieczne (regex) — można wstawić do wyrażenia ścieżki JSON.
        var extract = $"p.plugin_data->'{pluginId}'->>'{jsonPath}'";
        var pName = $"pf{pIndex++}";

        switch (op)
        {
            case "eq":
                parameters.Add(pName, val);
                return $"{extract} = @{pName}";
            case "gt":
                if (!double.TryParse(val, System.Globalization.CultureInfo.InvariantCulture, out var gtv))
                    throw new ArgumentException($"Value must be numeric for 'gt' operator: {val}");
                parameters.Add(pName, gtv);
                return $"({extract})::double precision > @{pName}";
            case "lt":
                if (!double.TryParse(val, System.Globalization.CultureInfo.InvariantCulture, out var ltv))
                    throw new ArgumentException($"Value must be numeric for 'lt' operator: {val}");
                parameters.Add(pName, ltv);
                return $"({extract})::double precision < @{pName}";
            case "exists":
                parameters.Add(pName, jsonPath);
                parameters.Add(pName + "p", pluginId);
                return $"jsonb_exists(p.plugin_data->@{pName}p, @{pName})";
            case "bool":
                parameters.Add(pName, string.Equals(val, "true", StringComparison.OrdinalIgnoreCase));
                return $"({extract})::boolean = @{pName}";
            default:
                throw new ArgumentException($"Unsupported operator: {op}");
        }
    }
}
