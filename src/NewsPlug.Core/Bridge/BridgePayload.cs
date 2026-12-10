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

    /// <summary>Nicht leerer Text, an den Rändern gekürzt und höchstens <paramref name="maxLength"/> Zeichen lang.</summary>
    /// <exception cref="BridgeException">Feld fehlt, ist kein Text, leer oder zu lang.</exception>
    public static string RequireString(JsonElement? payload, string name, int maxLength = 500)
    {
        return OptionalString(payload, name, maxLength)
            ?? throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ fehlt oder ist leer.");
    }

    /// <summary>Text wie bei <see cref="RequireString"/>; fehlend, <c>null</c> oder leer ergibt <c>null</c>.</summary>
    /// <exception cref="BridgeException">Feld ist kein Text oder zu lang.</exception>
    public static string? OptionalString(JsonElement? payload, string name, int maxLength = 500)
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

    /// <summary>Wahrheitswert; fehlend oder <c>null</c> ergibt <paramref name="fallback"/>.</summary>
    /// <exception cref="BridgeException">Feld ist kein Wahrheitswert.</exception>
    public static bool OptionalBool(JsonElement? payload, string name, bool fallback)
    {
        if (!TryGetField(payload, name, out var field))
        {
            return fallback;
        }

        return field.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ muss true oder false sein."),
        };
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
