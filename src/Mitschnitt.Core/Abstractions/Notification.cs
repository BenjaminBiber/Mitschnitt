namespace Mitschnitt.Core.Abstractions;

/// <summary>Eine Benachrichtigung.</summary>
/// <param name="Title">Überschrift, z. B. „Neue Folge“.</param>
/// <param name="Message">Text, z. B. „Neue Folge: &lt;Titel&gt; (6:12)“.</param>
/// <param name="Route">Ziel nach Klick als Route der Oberfläche (Ereignis <c>navigate</c>), z. B. <c>/episodes/12</c>.</param>
/// <param name="IsError">Fehler- statt Info-Symbol.</param>
public sealed record Notification(string Title, string Message, string? Route = null, bool IsError = false);
