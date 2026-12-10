using System.Text.Json;

namespace NewsPlug.Core.Bridge;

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
        if (payload is not { ValueKind: JsonValueKind.Object } value
            || !value.TryGetProperty(name, out var field)
            || field.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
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

    /// <summary>Text oder null, wenn das Feld (oder die ganze Anfrage) fehlt oder null ist.</summary>
    /// <exception cref="BridgeException">Feld ist weder Text noch null.</exception>
    public static string? OptionalString(JsonElement? payload, string name)
    {
        var field = Optional(payload, name);
        return field switch
        {
            null => null,
            { ValueKind: JsonValueKind.String } value => value.GetString(),
            _ => throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ muss Text sein."),
        };
    }

    /// <summary>Wahrheitswert oder null, wenn das Feld fehlt oder null ist.</summary>
    /// <exception cref="BridgeException">Feld ist weder true/false noch null.</exception>
    public static bool? OptionalBool(JsonElement? payload, string name)
    {
        var field = Optional(payload, name);
        return field switch
        {
            null => null,
            { ValueKind: JsonValueKind.True } => true,
            { ValueKind: JsonValueKind.False } => false,
            _ => throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ muss true oder false sein."),
        };
    }

    /// <summary>Wahrheitswert, der angegeben sein muss.</summary>
    /// <exception cref="BridgeException">Feld fehlt oder ist nicht true/false.</exception>
    public static bool RequireBool(JsonElement? payload, string name) =>
        OptionalBool(payload, name) ?? throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ fehlt oder ist kein Wahrheitswert.");

    private static JsonElement? Optional(JsonElement? payload, string name)
    {
        if (payload is not { ValueKind: JsonValueKind.Object } value)
        {
            return null;
        }

        return value.TryGetProperty(name, out var field) && field.ValueKind != JsonValueKind.Null ? field : null;
    }
}
