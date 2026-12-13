namespace Mitschnitt.Core.Hosting;

/// <summary>Kommandozeile nach contracts/ui-contract.md › Kommandozeile.</summary>
public sealed record CommandLineOptions(bool Background, bool RunNow)
{
    /// <summary>Start ohne Fenster, z. B. aus dem Autostart.</summary>
    public const string BackgroundSwitch = "--background";

    /// <summary>
    /// Befehl an eine bereits laufende Instanz; <c>null</c> bei <c>--background</c>, damit ein doppelter
    /// Autostart kein Fenster öffnet.
    /// </summary>
    public InstanceCommand? CommandForRunningInstance =>
        RunNow ? InstanceCommand.RunNow
        : Background ? null
        : InstanceCommand.Show;

    /// <summary>Liest die Argumente; Unbekanntes (auch <c>--veloapp-*</c>) wird ignoriert.</summary>
    public static CommandLineOptions Parse(IReadOnlyList<string> args)
    {
        var background = false;
        var runNow = false;
        foreach (var arg in args)
        {
            if (string.Equals(arg, BackgroundSwitch, StringComparison.OrdinalIgnoreCase))
            {
                background = true;
            }
            else if (string.Equals(arg, "--run-now", StringComparison.OrdinalIgnoreCase))
            {
                runNow = true;
            }
        }

        return new CommandLineOptions(background, runNow);
    }
}
