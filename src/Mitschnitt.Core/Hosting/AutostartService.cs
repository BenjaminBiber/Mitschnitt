using Mitschnitt.Core.Abstractions;

namespace Mitschnitt.Core.Hosting;

/// <summary>
/// Hält den Autostart-Eintrag „Mitschnitt“ passend zur Einstellung <c>autostart</c>: gestartet wird die App mit
/// <c>--background</c>, also ohne Fenster (contracts/ui-contract.md › Kommandozeile).
/// </summary>
public sealed class AutostartService(IRunKeyStore runKey, string executablePath)
{
    /// <summary>Name des Eintrags.</summary>
    public const string EntryName = "Mitschnitt";

    /// <summary>Name des Eintrags aus der Zeit, als die App technisch noch „NewsPlug“ hieß.</summary>
    public const string LegacyEntryName = "NewsPlug";

    private readonly IRunKeyStore _runKey = runKey ?? throw new ArgumentNullException(nameof(runKey));

    /// <summary>Erwartete Befehlszeile.</summary>
    public string Command { get; } = $"\"{executablePath}\" {CommandLineOptions.BackgroundSwitch}";

    /// <summary>Ein Eintrag existiert (gleich, wohin er zeigt).</summary>
    public bool IsEnabled => _runKey.Get(EntryName) is not null;

    /// <summary>Legt den Eintrag an bzw. korrigiert ihn (z. B. nach Update an anderen Pfad) oder entfernt ihn.</summary>
    public void Apply(bool enabled)
    {
        // Der alte Eintrag würde sonst weiter die frühere Installation starten.
        if (_runKey.Get(LegacyEntryName) is not null)
        {
            _runKey.Delete(LegacyEntryName);
        }

        if (!enabled)
        {
            _runKey.Delete(EntryName);
            return;
        }

        if (!string.Equals(_runKey.Get(EntryName), Command, StringComparison.OrdinalIgnoreCase))
        {
            _runKey.Set(EntryName, Command);
        }
    }
}
