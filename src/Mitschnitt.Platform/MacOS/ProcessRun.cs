namespace Mitschnitt.Platform.MacOS;

/// <summary>Ergebnis eines Systemprogramms.</summary>
/// <param name="ExitCode">Rückgabewert; -1, wenn es nicht startete oder abgebrochen wurde.</param>
/// <param name="StdOut">Standardausgabe.</param>
/// <param name="StdErr">Fehlerausgabe.</param>
/// <param name="TimedOut">Wurde nach Ablauf der Frist beendet.</param>
public sealed record ProcessRun(int ExitCode, string StdOut, string StdErr, bool TimedOut = false)
{
    /// <summary>Lief durch und meldete Erfolg.</summary>
    public bool Succeeded => !TimedOut && ExitCode == 0;
}
