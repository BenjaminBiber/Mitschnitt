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

    /// <summary>Text oder null, wenn das Feld fehlt oder <c>null</c> ist.</summary>
    /// <exception cref="BridgeException">Feld ist weder Text noch <c>null</c>.</exception>
    public static string? OptionalString(JsonElement? payload, string name)
    {
        if (payload is not { ValueKind: JsonValueKind.Object } value || !value.TryGetProperty(name, out var field))
        {
            return null;
        }

        return field.ValueKind switch
        {
            JsonValueKind.String => field.GetString(),
            JsonValueKind.Null => null,
            _ => throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“ muss ein Text sein."),
        };
    }
}
