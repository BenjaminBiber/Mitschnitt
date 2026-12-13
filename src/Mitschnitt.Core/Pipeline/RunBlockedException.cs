namespace Mitschnitt.Core.Pipeline;

/// <summary>Claude ist nicht nutzbar (fehlt, nicht angemeldet): der Lauf endet mit <c>BLOCKED</c>.</summary>
/// <param name="message">Verständliche Ursache mit Anleitung.</param>
/// <param name="loginRequired">Das Claude-Konto ist nicht (mehr) angemeldet; die Benachrichtigung führt zu Einstellungen › Claude.</param>
public sealed class RunBlockedException(string message, bool loginRequired = false) : Exception(message)
{
    /// <summary>Das Claude-Konto muss neu angemeldet werden.</summary>
    public bool LoginRequired { get; } = loginRequired;
}
