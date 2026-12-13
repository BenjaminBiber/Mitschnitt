namespace Mitschnitt.Core.Speech;

/// <summary>Skript einer Folge: Titel, Hook, Dialog und Schlussblock „Für deine Projekte“ (Stimme A, je Vorschlag ein Text).</summary>
public sealed record ScriptDraft(string Title, string Hook, IReadOnlyList<DialogueTurn> Dialogue, IReadOnlyList<string> Closing);
