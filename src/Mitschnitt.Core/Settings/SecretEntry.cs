namespace Mitschnitt.Core.Settings;

/// <summary>Ein Schlüssel im Reiter „Zugänge“: Dienstname im Speicher, Anzeigename und ob ein Wert hinterlegt ist.</summary>
/// <param name="Service">Dienstname im <see cref="Abstractions.ISecretStore"/>, z. B. <c>elevenlabs</c>.</param>
/// <param name="Label">Anzeigename.</param>
/// <param name="Hint">Kurzer Hinweis, wofür der Schlüssel gebraucht wird.</param>
/// <param name="IsSet">Ob ein Wert hinterlegt ist; der Wert selbst verlässt den Host nie.</param>
public sealed record SecretEntry(string Service, string Label, string Hint, bool IsSet);
