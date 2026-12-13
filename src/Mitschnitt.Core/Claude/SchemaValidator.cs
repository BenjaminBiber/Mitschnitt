using System.Text.Json;

namespace Mitschnitt.Core.Claude;

/// <summary>
/// Prüft ein JSON-Ergebnis gegen ein JSON-Schema. Unterstützt die Teilmenge, die die Schemas unter
/// <c>Prompts/Schemas/</c> nutzen: <c>type</c> (auch als Liste), <c>enum</c>, <c>const</c>, <c>properties</c>,
/// <c>required</c>, <c>additionalProperties</c>, <c>items</c>, <c>minItems</c>/<c>maxItems</c>,
/// <c>minLength</c>/<c>maxLength</c>, <c>minimum</c>/<c>maximum</c>. Andere Schlüsselwörter werden ignoriert.
/// </summary>
public static class SchemaValidator
{
    /// <summary>Liefert die Verletzungen als „Pfad: Meldung“; leer heißt gültig.</summary>
    public static IReadOnlyList<string> Validate(string json, string schema)
    {
        ArgumentNullException.ThrowIfNull(schema);
        using var schemaDocument = JsonDocument.Parse(schema);
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            return [$"$: kein gültiges JSON ({ex.Message})"];
        }

        using (document)
        {
            var errors = new List<string>();
            Check(document.RootElement, schemaDocument.RootElement, "$", errors);
            return errors;
        }
    }

    private static void Check(JsonElement value, JsonElement schema, string path, List<string> errors)
    {
        if (schema.ValueKind == JsonValueKind.False)
        {
            errors.Add($"{path}: nicht erlaubt");
            return;
        }

        if (schema.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        if (schema.TryGetProperty("type", out var type) && !MatchesType(value, type))
        {
            errors.Add($"{path}: erwartet {TypeText(type)}, erhalten {KindName(value)}");
            return;
        }

        if (schema.TryGetProperty("const", out var constant) && !JsonElement.DeepEquals(value, constant))
        {
            errors.Add($"{path}: erwartet {constant.GetRawText()}");
        }

        if (schema.TryGetProperty("enum", out var allowed) && allowed.ValueKind == JsonValueKind.Array
            && !allowed.EnumerateArray().Any(a => JsonElement.DeepEquals(value, a)))
        {
            errors.Add($"{path}: nicht in {allowed.GetRawText()}");
        }

        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                CheckObject(value, schema, path, errors);
                break;
            case JsonValueKind.Array:
                CheckArray(value, schema, path, errors);
                break;
            case JsonValueKind.String:
                var length = value.GetString()!.Length;
                if (Limit(schema, "minLength") is { } minLength && length < minLength)
                {
                    errors.Add($"{path}: kürzer als {minLength} Zeichen");
                }

                if (Limit(schema, "maxLength") is { } maxLength && length > maxLength)
                {
                    errors.Add($"{path}: länger als {maxLength} Zeichen");
                }

                break;
            case JsonValueKind.Number:
                var number = value.GetDouble();
                if (Limit(schema, "minimum") is { } minimum && number < minimum)
                {
                    errors.Add($"{path}: kleiner als {minimum}");
                }

                if (Limit(schema, "maximum") is { } maximum && number > maximum)
                {
                    errors.Add($"{path}: größer als {maximum}");
                }

                break;
        }
    }

    private static void CheckObject(JsonElement value, JsonElement schema, string path, List<string> errors)
    {
        if (schema.TryGetProperty("required", out var required) && required.ValueKind == JsonValueKind.Array)
        {
            foreach (var name in required.EnumerateArray().Select(r => r.GetString()).OfType<string>())
            {
                if (!value.TryGetProperty(name, out _))
                {
                    errors.Add($"{path}.{name}: fehlt");
                }
            }
        }

        var properties = schema.TryGetProperty("properties", out var p) && p.ValueKind == JsonValueKind.Object ? p : default;
        schema.TryGetProperty("additionalProperties", out var additional);
        foreach (var property in value.EnumerateObject())
        {
            var propertyPath = $"{path}.{property.Name}";
            if (properties.ValueKind == JsonValueKind.Object && properties.TryGetProperty(property.Name, out var propertySchema))
            {
                Check(property.Value, propertySchema, propertyPath, errors);
            }
            else if (additional.ValueKind == JsonValueKind.False)
            {
                errors.Add($"{propertyPath}: nicht erlaubt");
            }
            else if (additional.ValueKind == JsonValueKind.Object)
            {
                Check(property.Value, additional, propertyPath, errors);
            }
        }
    }

    private static void CheckArray(JsonElement value, JsonElement schema, string path, List<string> errors)
    {
        var count = value.GetArrayLength();
        if (Limit(schema, "minItems") is { } minItems && count < minItems)
        {
            errors.Add($"{path}: weniger als {minItems} Einträge");
        }

        if (Limit(schema, "maxItems") is { } maxItems && count > maxItems)
        {
            errors.Add($"{path}: mehr als {maxItems} Einträge");
        }

        if (schema.TryGetProperty("items", out var items))
        {
            var index = 0;
            foreach (var item in value.EnumerateArray())
            {
                Check(item, items, $"{path}[{index++}]", errors);
            }
        }
    }

    private static bool MatchesType(JsonElement value, JsonElement type) => type.ValueKind switch
    {
        JsonValueKind.String => MatchesType(value, type.GetString()!),
        JsonValueKind.Array => type.EnumerateArray().Any(t => t.ValueKind == JsonValueKind.String && MatchesType(value, t.GetString()!)),
        _ => true,
    };

    private static bool MatchesType(JsonElement value, string type) => type switch
    {
        "object" => value.ValueKind == JsonValueKind.Object,
        "array" => value.ValueKind == JsonValueKind.Array,
        "string" => value.ValueKind == JsonValueKind.String,
        "number" => value.ValueKind == JsonValueKind.Number,
        "integer" => value.ValueKind == JsonValueKind.Number && value.GetDouble() == Math.Floor(value.GetDouble()),
        "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
        "null" => value.ValueKind == JsonValueKind.Null,
        _ => true,
    };

    private static string TypeText(JsonElement type) =>
        type.ValueKind == JsonValueKind.Array ? string.Join("|", type.EnumerateArray().Select(t => t.GetString())) : type.GetString() ?? "?";

    private static string KindName(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => "object",
        JsonValueKind.Array => "array",
        JsonValueKind.String => "string",
        JsonValueKind.Number => "number",
        JsonValueKind.True or JsonValueKind.False => "boolean",
        _ => "null",
    };

    private static double? Limit(JsonElement schema, string name) =>
        schema.TryGetProperty(name, out var limit) && limit.ValueKind == JsonValueKind.Number ? limit.GetDouble() : null;
}
