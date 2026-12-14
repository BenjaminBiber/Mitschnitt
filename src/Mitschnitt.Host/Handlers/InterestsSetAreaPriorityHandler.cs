using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Host.Handlers;

/// <summary>
/// Bridge-Anfrage <c>interests.setAreaPriority</c> <c>{area, priority: LOW|NORMAL|HIGH}</c>: setzt die Wichtigkeit eines
/// Themenbereichs in <c>settings.json</c>; unbekannter Bereich oder Wert → <c>VALIDATION</c>. Antwort <c>{area, priority}</c>.
/// </summary>
public sealed class InterestsSetAreaPriorityHandler(SettingsEditor editor) : IBridgeHandler
{
    public string Type => "interests.setAreaPriority";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var area = BridgePayload.RequireString(payload, "area", 40);
        var priority = BridgePayload.RequireNullableEnum<AreaPriority>(payload, "priority")
            ?? throw new BridgeException(BridgeErrorCodes.Validation, "„priority“ fehlt.");
        var saved = editor.SetAreaPriority(area, priority);
        return Task.FromResult<object?>(new { Area = area, Priority = DbValue.FromEnum(saved) });
    }
}
