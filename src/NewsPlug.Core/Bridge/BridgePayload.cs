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

    /// <summary>Text oder null, wenn das Feld fehlt oder null ist.</summary>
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
        OptionalBool(payload, name) ?? throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ fehlt.");

    private static JsonElement? Optional(JsonElement? payload, string name)
    {
        if (payload is not { ValueKind: JsonValueKind.Object } value)
        {
            throw new BridgeException(BridgeErrorCodes.Validation, "Die Anfrage braucht Angaben.");
        }

        return value.TryGetProperty(name, out var field) && field.ValueKind != JsonValueKind.Null ? field : null;
    }
}
