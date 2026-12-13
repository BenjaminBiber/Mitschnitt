namespace Mitschnitt.Core.Claude;

/// <summary>Ein wählbares Claude-Konto für <c>claude.profiles</c>.</summary>
/// <param name="Key">Wert für <c>settings.claude.profile</c>: <c>standard</c> oder Name des MCACC-Profils.</param>
/// <param name="Label">Anzeigename.</param>
/// <param name="IsStandard">Standard-Login ohne <c>CLAUDE_CONFIG_DIR</c>.</param>
public sealed record ClaudeProfileOption(string Key, string Label, bool IsStandard);
