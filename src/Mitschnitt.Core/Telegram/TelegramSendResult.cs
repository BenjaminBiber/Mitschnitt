namespace Mitschnitt.Core.Telegram;

/// <summary>Was von einer Folge an Telegram ging.</summary>
/// <param name="Audio">Audio gesendet.</param>
/// <param name="Report">Bericht (bzw. Flaute-Hinweis) gesendet.</param>
/// <param name="Notes">Was entfiel, z. B. eine zu große Audio.</param>
public sealed record TelegramSendResult(bool Audio, bool Report, IReadOnlyList<string> Notes);
