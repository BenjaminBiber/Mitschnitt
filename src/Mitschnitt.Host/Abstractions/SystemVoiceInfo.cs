namespace Mitschnitt.Host.Abstractions;

/// <summary>Eine installierte Stimme des Systems.</summary>
/// <param name="Id">Kennung des Systems.</param>
/// <param name="DisplayName">Anzeigename.</param>
/// <param name="Language">Sprachkennung, z. B. <c>de-DE</c>.</param>
public sealed record SystemVoiceInfo(string Id, string DisplayName, string Language);
