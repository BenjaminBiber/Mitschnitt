namespace Mitschnitt.Core.Claude;

/// <summary>Ein Claude-Konto: Standard-Login (<see cref="ConfigDirectory"/> ist <c>null</c>) oder MCACC-Profil.</summary>
/// <param name="Name">Anzeigename, beim Standard-Login „Standard“.</param>
/// <param name="ConfigDirectory">Wert für <c>CLAUDE_CONFIG_DIR</c> oder <c>null</c>.</param>
public sealed record ClaudeProfile(string Name, string? ConfigDirectory)
{
    /// <summary>Standard-Login ohne <c>CLAUDE_CONFIG_DIR</c>.</summary>
    public static ClaudeProfile Standard { get; } = new("Standard", null);
}
