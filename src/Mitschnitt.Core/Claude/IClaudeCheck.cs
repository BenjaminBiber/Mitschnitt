namespace Mitschnitt.Core.Claude;

/// <summary>Vorprüfung des <c>claude</c>-Programms für ein Konto (contracts/claude-aufruf.md › Vorprüfung).</summary>
public interface IClaudeCheck
{
    /// <summary>Prüft das Konto <paramref name="profile"/>; <c>null</c> nimmt das Konto aus den Einstellungen.</summary>
    Task<ClaudeCheck> CheckAsync(string? profile, CancellationToken cancellationToken);
}
