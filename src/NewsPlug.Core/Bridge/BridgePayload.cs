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
}
