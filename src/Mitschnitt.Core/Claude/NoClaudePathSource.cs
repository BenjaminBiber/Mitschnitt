namespace Mitschnitt.Core.Claude;

/// <summary>Keine zusätzlichen Verzeichnisse (Windows: PATH der App genügt).</summary>
public sealed class NoClaudePathSource : IClaudePathSource
{
    /// <inheritdoc />
    public IReadOnlyList<string> Directories() => [];
}
