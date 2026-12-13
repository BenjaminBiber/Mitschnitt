using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Mitschnitt.Core.Bridge;

/// <summary>
/// Verteilt Anfragen der Oberfläche an die <see cref="IBridgeHandler"/> und baut die Antworten im Format aus
/// contracts/webview-bridge.md. Unbekannte oder fehlerhafte Nachrichten werden geloggt und ignoriert.
/// </summary>
public sealed class BridgeDispatcher
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);

    private readonly Dictionary<string, IBridgeHandler> _handlers = new(StringComparer.Ordinal);
    private readonly ILogger _logger;

    /// <summary>Erzeugt den Verteiler; jeder Anfragetyp darf nur einmal vorkommen.</summary>
    public BridgeDispatcher(IEnumerable<IBridgeHandler> handlers, ILogger<BridgeDispatcher>? logger = null)
    {
        foreach (var handler in handlers)
        {
            if (!_handlers.TryAdd(handler.Type, handler))
            {
                throw new ArgumentException($"Bridge-Typ '{handler.Type}' ist doppelt registriert.", nameof(handlers));
            }
        }

        _logger = logger ?? NullLogger<BridgeDispatcher>.Instance;
    }

    /// <summary>Verarbeitet eine Anfrage; liefert die Antwort als JSON oder <c>null</c>, wenn nichts zu antworten ist.</summary>
    public async Task<string?> DispatchAsync(string message, CancellationToken cancellationToken)
    {
        if (!TryReadRequest(message, out var type, out var id, out var payload))
        {
            _logger.LogWarning("Bridge: fehlerhafte Nachricht ignoriert.");
            return null;
        }

        if (!_handlers.TryGetValue(type, out var handler))
        {
            _logger.LogWarning("Bridge: unbekannter Typ {Type} ignoriert.", type);
            return null;
        }

        try
        {
            var result = await handler.HandleAsync(payload, cancellationToken);
            return CreateResponse(type, id, result);
        }
        catch (BridgeException ex)
        {
            _logger.LogInformation("Bridge: {Type} abgelehnt mit {Code}.", type, ex.Code);
            return CreateError(type, id, ex.Code, ex.Message);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Bridge: {Type} ist fehlgeschlagen.", type);
            return CreateError(type, id, BridgeErrorCodes.Internal, "Interner Fehler – Details stehen im Log.");
        }
    }

    /// <summary>Ereignis vom Host an die Oberfläche (ohne <c>id</c>).</summary>
    public static string CreateEvent(string type, object? payload)
    {
        var message = new JsonObject
        {
            ["type"] = type,
            ["payload"] = JsonSerializer.SerializeToNode(payload, _jsonOptions),
        };
        return message.ToJsonString(_jsonOptions);
    }

    private static string CreateResponse(string type, string id, object? payload)
    {
        var message = new JsonObject
        {
            ["type"] = type + ".result",
            ["id"] = id,
            ["ok"] = true,
            ["payload"] = JsonSerializer.SerializeToNode(payload, _jsonOptions),
        };
        return message.ToJsonString(_jsonOptions);
    }

    private static string CreateError(string type, string id, string code, string text)
    {
        var message = new JsonObject
        {
            ["type"] = type + ".result",
            ["id"] = id,
            ["ok"] = false,
            ["error"] = new JsonObject { ["code"] = code, ["message"] = text },
        };
        return message.ToJsonString(_jsonOptions);
    }

    private static bool TryReadRequest(string message, out string type, out string id, out JsonElement? payload)
    {
        type = string.Empty;
        id = string.Empty;
        payload = null;
        JsonElement root;
        try
        {
            using var document = JsonDocument.Parse(message);
            root = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return false;
        }

        if (root.ValueKind != JsonValueKind.Object
            || !TryGetString(root, "type", out type)
            || !TryGetString(root, "id", out id))
        {
            return false;
        }

        if (root.TryGetProperty("payload", out var value) && value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))
        {
            payload = value;
        }

        return true;
    }

    private static bool TryGetString(JsonElement root, string name, out string value)
    {
        value = string.Empty;
        if (!root.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = element.GetString() ?? string.Empty;
        return value.Length > 0;
    }
}
