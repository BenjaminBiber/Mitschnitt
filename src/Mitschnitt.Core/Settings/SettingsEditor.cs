using System.Text.Json;
using System.Text.Json.Nodes;
using Mitschnitt.Core.Bridge;

namespace Mitschnitt.Core.Settings;

/// <summary>
/// Bridge-Anfragen <c>settings.get</c> und <c>settings.save</c> (contracts/webview-bridge.md › Einstellungen):
/// Einstellungen im Format von <c>settings.json</c> lesen, prüfen und speichern. Ungültiges wird nicht gespeichert.
/// </summary>
public sealed class SettingsEditor
{
    private readonly SettingsStore _store;
    private readonly SettingsValidator _validator;
    private readonly Lock _lock = new();

    /// <summary>Erzeugt den Editor über dem Speicher; <paramref name="validator"/> ersetzt in Tests das Dateisystem.</summary>
    public SettingsEditor(SettingsStore store, SettingsValidator? validator = null)
    {
        _store = store;
        _validator = validator ?? new SettingsValidator();
    }

    /// <summary>Gespeicherte Einstellungen als JSON-Objekt.</summary>
    public JsonObject Get()
    {
        lock (_lock)
        {
            return SettingsStore.ToJson(_store.Load());
        }
    }

    /// <summary>
    /// Prüft und speichert die vollständigen Einstellungen aus der Oberfläche. Fehlende Felder bekommen ihre Defaults;
    /// <c>onboardingCompleted</c> bleibt wie gespeichert, denn das setzt nur die Ersteinrichtung, ebenso der verbundene
    /// Telegram-Chat.
    /// </summary>
    /// <returns>Die gespeicherten Einstellungen.</returns>
    /// <exception cref="BridgeException"><c>VALIDATION</c> mit allen Fehlermeldungen, eine je Zeile.</exception>
    public JsonObject Save(JsonElement? payload)
    {
        if (payload is not { ValueKind: JsonValueKind.Object } json)
        {
            throw new BridgeException(BridgeErrorCodes.Validation, "Die Einstellungen fehlen.");
        }

        AppSettings incoming;
        try
        {
            incoming = SettingsStore.FromJson<AppSettings>(json);
        }
        catch (JsonException)
        {
            throw new BridgeException(BridgeErrorCodes.Validation, "Die Einstellungen enthalten ungültige Werte.");
        }

        incoming = Normalize(incoming);
        var errors = _validator.Validate(incoming);
        if (errors.Count > 0)
        {
            throw new BridgeException(BridgeErrorCodes.Validation, string.Join('\n', errors));
        }

        lock (_lock)
        {
            // Den Telegram-Chat setzen nur telegram.connect und telegram.disconnect (TelegramService), die Wichtigkeit
            // der Bereiche nur SetAreaPriority (Themen-Ansicht).
            var stored = _store.Load();
            var saved = incoming with
            {
                OnboardingCompleted = stored.OnboardingCompleted,
                AreaPriorities = stored.AreaPriorities,
                Telegram = incoming.Telegram with { ChatId = stored.Telegram.ChatId, ChatName = stored.Telegram.ChatName },
            };
            _store.Save(saved);
            return SettingsStore.ToJson(saved);
        }
    }

    /// <summary>Setzt die Wichtigkeit eines Themenbereichs; normal entfernt den Eintrag.</summary>
    /// <exception cref="BridgeException"><c>VALIDATION</c> bei unbekanntem Bereich.</exception>
    public AreaPriority SetAreaPriority(string area, AreaPriority priority)
    {
        if (Interests.TopicAreas.Find(area) is null)
        {
            throw new BridgeException(BridgeErrorCodes.Validation, $"Unbekannter Themenbereich „{area}“.");
        }

        lock (_lock)
        {
            var stored = _store.Load();
            var priorities = new Dictionary<string, AreaPriority>(stored.AreaPriorities, StringComparer.Ordinal);
            if (priority == AreaPriority.Normal)
            {
                priorities.Remove(area);
            }
            else
            {
                priorities[area] = priority;
            }

            _store.Save(stored with { AreaPriorities = priorities });
            return priority;
        }
    }

    private static AppSettings Normalize(AppSettings settings)
    {
        static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        return settings with
        {
            Schedule = settings.Schedule with { Time = settings.Schedule.Time.Trim() },
            OutputFolder = Blank(settings.OutputFolder),
            Claude = settings.Claude with
            {
                Profile = Blank(settings.Claude.Profile) ?? new ClaudeSettings().Profile,
                ExecutablePath = Blank(settings.Claude.ExecutablePath),
            },
            Speech = settings.Speech with
            {
                VoiceA = settings.Speech.VoiceA.Trim(),
                VoiceB = settings.Speech.VoiceB.Trim(),
                WindowsVoiceA = Blank(settings.Speech.WindowsVoiceA),
                WindowsVoiceB = Blank(settings.Speech.WindowsVoiceB),
            },
        };
    }
}
