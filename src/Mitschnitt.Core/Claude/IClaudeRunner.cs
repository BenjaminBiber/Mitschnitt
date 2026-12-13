namespace Mitschnitt.Core.Claude;

/// <summary>Einziger Weg der App zu einem Sprachmodell (contracts/claude-aufruf.md).</summary>
public interface IClaudeRunner
{
    /// <summary>Führt einen Aufruf aus und klassifiziert das Ergebnis; wirft nur bei Abbruch über <paramref name="cancellationToken"/>.</summary>
    Task<ClaudeOutcome> RunAsync(ClaudeRequest request, CancellationToken cancellationToken);
}
