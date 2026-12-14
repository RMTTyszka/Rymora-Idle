using System.Text.Json;
using System.Text.Json.Serialization;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>
/// Reads and writes a <see cref="PropertyType"/> by name. Names from before the rename of 2026-12-14
/// (PowerAttack, PowerDamage) are read as their new names, so older saves keep loading.
/// </summary>
public sealed class PropertyTypeJsonConverter : JsonConverter<PropertyType>
{
    private static readonly IReadOnlyDictionary<string, string> RenamedProperties = new Dictionary<string, string>
    {
        ["PowerAttack"] = nameof(PropertyType.SpecialHit),
        ["PowerDamage"] = nameof(PropertyType.SpecialPower)
    };

    /// <summary>The current name of a property saved under <paramref name="name"/>, which may be one of the old names.</summary>
    public static string CurrentName(string name) => RenamedProperties.GetValueOrDefault(name, name);

    public override PropertyType Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var name = CurrentName(reader.GetString() ?? string.Empty);
        return Enum.TryParse<PropertyType>(name, out var property)
            ? property
            : throw new JsonException($"Unknown PropertyType value: {name}.");
    }

    public override void Write(Utf8JsonWriter writer, PropertyType value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());

    public override PropertyType ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        Read(ref reader, typeToConvert, options);

    public override void WriteAsPropertyName(Utf8JsonWriter writer, PropertyType value, JsonSerializerOptions options) =>
        writer.WritePropertyName(value.ToString());
}
