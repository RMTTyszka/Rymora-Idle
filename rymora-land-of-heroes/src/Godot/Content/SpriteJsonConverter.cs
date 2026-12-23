using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.GodotAdapter.Content;

/// <summary>
/// Reads a sprite as a plain path (the original format, scale 1) or as <c>{ "path": "...", "scale": 1.5 }</c>.
/// </summary>
internal sealed class SpriteJsonConverter : JsonConverter<SpriteDefinition>
{
    public override SpriteDefinition Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            return new SpriteDefinition(reader.GetString() ?? "");
        }

        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("A sprite is a path or an object with a path and a scale.");
        }

        string? path = null;
        var scale = 1.0;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            var property = reader.GetString();
            reader.Read();
            if (string.Equals(property, "path", StringComparison.OrdinalIgnoreCase))
            {
                path = reader.GetString();
            }
            else if (string.Equals(property, "scale", StringComparison.OrdinalIgnoreCase))
            {
                scale = reader.GetDouble();
            }
            else
            {
                reader.Skip();
            }
        }

        return new SpriteDefinition(path ?? "", scale);
    }

    public override void Write(Utf8JsonWriter writer, SpriteDefinition value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("path", value.Path);
        writer.WriteNumber("scale", value.Scale);
        writer.WriteEndObject();
    }
}
