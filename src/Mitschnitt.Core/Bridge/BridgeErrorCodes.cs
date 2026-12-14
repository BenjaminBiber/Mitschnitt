namespace Mitschnitt.Core.Bridge;

/// <summary>Fehlercodes der Bridge (contracts/webview-bridge.md › Format).</summary>
public static class BridgeErrorCodes
{
    /// <summary>Eingabe ungültig.</summary>
    public const string Validation = "VALIDATION";

    /// <summary>Gesuchter Eintrag existiert nicht.</summary>
    public const string NotFound = "NOT_FOUND";

    /// <summary>Widerspricht dem Zustand, z. B. Lauf bereits aktiv.</summary>
    public const string Conflict = "CONFLICT";

    /// <summary>Dienst oder Funktion gerade nicht verfügbar.</summary>
    public const string Unavailable = "UNAVAILABLE";

    /// <summary>Eintrag ist gesperrt (Sperrliste); die Oberfläche bietet „Sperre aufheben“ an.</summary>
    public const string Blocked = "BLOCKED";

    /// <summary>Unerwarteter Fehler; Details nur im Log.</summary>
    public const string Internal = "INTERNAL";
}
