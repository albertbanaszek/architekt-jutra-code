using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Aj.Api.Core;

/// <summary>
/// Serializuje DateTime jak Java LocalDateTime — bez strefy/sufiksu Z (część kontraktu).
/// Java zwraca np. "2026-06-05T18:50:43.510227"; .NET domyślnie dokleja "Z" dla Kind=Utc.
/// Format z mikrosekundami (do 7 cyfr), trailing zeros obcinane jak w Jacksonie.
/// </summary>
public sealed class LocalDateTimeJsonConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type t, JsonSerializerOptions o)
        => DateTime.Parse(reader.GetString()!, CultureInfo.InvariantCulture,
            DateTimeStyles.None);

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions o)
    {
        // "yyyy-MM-ddTHH:mm:ss.FFFFFFF" — FFFFFFF = ułamki bez trailing zeros, bez Z.
        var s = value.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture);
        writer.WriteStringValue(s);
    }
}
