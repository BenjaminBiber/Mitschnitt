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

    /// <summary>Text eines Feldes; fehlt es oder ist es <c>null</c>, kommt <c>null</c> zurück.</summary>
    /// <exception cref="BridgeException">Das Feld ist vorhanden, aber kein Text.</exception>
    public static string? OptionalString(JsonElement? payload, string name)
    {
        if (payload is not { ValueKind: JsonValueKind.Object } value
            || !value.TryGetProperty(name, out var field)
            || field.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return field.ValueKind == JsonValueKind.String
            ? field.GetString()
            : throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ muss ein Text sein.");
    }

    /// <summary>Wahrheitswert eines Feldes.</summary>
    /// <exception cref="BridgeException">Feld fehlt oder ist kein <c>true</c>/<c>false</c>.</exception>
    public static bool RequireBool(JsonElement? payload, string name)
    {
        if (payload is { ValueKind: JsonValueKind.Object } value
            && value.TryGetProperty(name, out var field)
            && field.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return field.GetBoolean();
        }

        throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ fehlt oder ist kein Wahrheitswert.");
    }
}
