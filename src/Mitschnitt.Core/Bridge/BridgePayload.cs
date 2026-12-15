using System.Text.Json;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Bridge;

/// <summary>Liest Felder aus dem <c>payload</c> einer Anfrage; Fehlendes oder Ungültiges wird zu <c>VALIDATION</c>.</summary>
public static class BridgePayload
{
    /// <summary>Positive ganze Zahl, z. B. die ID in <c>{ "id": 12 }</c>.</summary>
    /// <exception cref="BridgeException">Feld fehlt oder ist keine positive ganze Zahl.</exception>
    public static long RequireId(JsonElement? payload, string name = "id")
    {
        if (payload is { ValueKind: JsonValueKind.Object } value
            && value.TryGetProperty(name, out var field)
            && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt64(out var id)
            && id > 0)
        {
            return id;
        }

        throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ fehlt oder ist keine gültige ID.");
    }

    /// <summary>Optionaler Monat <c>YYYY-MM</c>, z. B. in <c>{ "month": "2026-03" }</c>; ohne Angabe null.</summary>
    /// <exception cref="BridgeException">Das Feld ist kein Monat im Format <c>YYYY-MM</c>.</exception>
    public static string? OptionalMonth(JsonElement? payload, string name = "month")
    {
        if (!TryGetField(payload, name, out var field))
        {
            return null;
        }

        if (field.ValueKind == JsonValueKind.String
            && field.GetString() is { } text
            && DateTime.TryParseExact(text, "yyyy-MM", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out _))
        {
            return text;
        }

        throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ ist kein Monat im Format JJJJ-MM.");
    }

    /// <summary>Nicht leerer Text, an den Rändern gekürzt und höchstens <paramref name="maxLength"/> Zeichen lang.</summary>
    /// <exception cref="BridgeException">Feld fehlt, ist kein Text, leer oder zu lang.</exception>
    public static string RequireString(JsonElement? payload, string name, int maxLength = 500)
    {
        return OptionalText(payload, name, maxLength)
            ?? throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ fehlt oder ist leer.");
    }

    /// <summary>Text wie bei <see cref="RequireString"/>; fehlend, <c>null</c> oder leer ergibt <c>null</c>.</summary>
    /// <exception cref="BridgeException">Feld ist kein Text oder zu lang.</exception>
    public static string? OptionalText(JsonElement? payload, string name, int maxLength = 500)
    {
        if (!TryGetField(payload, name, out var field))
        {
            return null;
        }

        if (field.ValueKind != JsonValueKind.String)
        {
            throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ muss ein Text sein.");
        }

        var value = field.GetString()?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        if (value.Length > maxLength)
        {
            throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ darf höchstens {maxLength} Zeichen lang sein.");
        }

        return value;
    }

    /// <summary>Ganze Zahl oder null, wenn das Feld fehlt oder null ist.</summary>
    /// <exception cref="BridgeException">Feld ist keine ganze Zahl.</exception>
    public static int? OptionalInt(JsonElement? payload, string name)
    {
        if (!TryGetField(payload, name, out var field))
        {
            return null;
        }

        return field.ValueKind == JsonValueKind.Number && field.TryGetInt32(out var number)
            ? number
            : throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ muss eine ganze Zahl sein.");
    }

    /// <summary>ID oder null, wenn das Feld fehlt oder null ist.</summary>
    /// <exception cref="BridgeException">Feld ist keine gültige ID.</exception>
    public static long? OptionalId(JsonElement? payload, string name) =>
        TryGetField(payload, name, out _) ? RequireId(payload, name) : null;

    /// <summary>Liste von IDs ohne Dubletten; sie darf leer sein, muss aber angegeben sein.</summary>
    /// <exception cref="BridgeException">Feld fehlt, ist keine Liste oder enthält etwas anderes als IDs.</exception>
    public static IReadOnlyList<long> RequireIds(JsonElement? payload, string name) =>
        OptionalIds(payload, name) ?? throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ fehlt.");

    /// <summary>Wie <see cref="RequireIds"/>; fehlend oder null ergibt null.</summary>
    /// <exception cref="BridgeException">Feld ist keine Liste oder enthält etwas anderes als IDs.</exception>
    public static IReadOnlyList<long>? OptionalIds(JsonElement? payload, string name)
    {
        if (!TryGetField(payload, name, out var field))
        {
            return null;
        }

        if (field.ValueKind == JsonValueKind.Array)
        {
            var ids = new List<long>();
            foreach (var item in field.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Number || !item.TryGetInt64(out var id) || id <= 0)
                {
                    break;
                }

                ids.Add(id);
            }

            if (ids.Count == field.GetArrayLength())
            {
                return [.. ids.Distinct()];
            }
        }

        throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ muss eine Liste von IDs sein.");
    }

    /// <summary>Text unverändert oder null, wenn das Feld (oder die ganze Anfrage) fehlt oder null ist.</summary>
    /// <exception cref="BridgeException">Feld ist weder Text noch null.</exception>
    public static string? OptionalString(JsonElement? payload, string name)
    {
        if (!TryGetField(payload, name, out var field))
        {
            return null;
        }

        return field.ValueKind == JsonValueKind.String
            ? field.GetString()
            : throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ muss Text sein.");
    }

    /// <summary>Wahrheitswert oder null, wenn das Feld fehlt oder null ist.</summary>
    /// <exception cref="BridgeException">Feld ist weder true/false noch null.</exception>
    public static bool? OptionalBool(JsonElement? payload, string name)
    {
        if (!TryGetField(payload, name, out var field))
        {
            return null;
        }

        return field.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ muss true oder false sein."),
        };
    }

    /// <summary>Wahrheitswert; fehlend oder <c>null</c> ergibt <paramref name="fallback"/>.</summary>
    /// <exception cref="BridgeException">Feld ist kein Wahrheitswert.</exception>
    public static bool OptionalBool(JsonElement? payload, string name, bool fallback) =>
        OptionalBool(payload, name) ?? fallback;

    /// <summary>Wahrheitswert, der angegeben sein muss.</summary>
    /// <exception cref="BridgeException">Feld fehlt oder ist nicht true/false.</exception>
    public static bool RequireBool(JsonElement? payload, string name) =>
        OptionalBool(payload, name) ?? throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ fehlt oder ist kein Wahrheitswert.");

    /// <summary>
    /// Enum-Wert als <c>SCREAMING_SNAKE_CASE</c>-Text (z. B. <c>UP</c>); das Feld muss vorhanden sein, <c>null</c> ergibt <c>null</c>.
    /// </summary>
    /// <exception cref="BridgeException">Feld fehlt, ist kein Text oder passt zu keinem Wert.</exception>
    public static TEnum? RequireNullableEnum<TEnum>(JsonElement? payload, string name) where TEnum : struct, Enum
    {
        if (payload is not { ValueKind: JsonValueKind.Object } value || !value.TryGetProperty(name, out var field))
        {
            throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ fehlt.");
        }

        if (field.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (field.ValueKind == JsonValueKind.String && field.GetString() is { } text)
        {
            try
            {
                return DbValue.ToEnum<TEnum>(text);
            }
            catch (FormatException)
            {
                // fällt auf die Meldung unten
            }
        }

        throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ hat einen ungültigen Wert.");
    }

    /// <summary>Unterobjekt; fehlend oder <c>null</c> ergibt <c>null</c>.</summary>
    /// <exception cref="BridgeException">Feld ist kein Objekt.</exception>
    public static JsonElement? OptionalObject(JsonElement? payload, string name)
    {
        if (!TryGetField(payload, name, out var field))
        {
            return null;
        }

        return field.ValueKind == JsonValueKind.Object
            ? field
            : throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ muss ein Objekt sein.");
    }

    private static bool TryGetField(JsonElement? payload, string name, out JsonElement field)
    {
        field = default;
        return payload is { ValueKind: JsonValueKind.Object } value
            && value.TryGetProperty(name, out field)
            && field.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined);
    }
}
