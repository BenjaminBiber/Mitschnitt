using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Filter für Quellenvorschläge aus Katalog und Claude: Gesperrtes (spec.md › FR-058) wird nicht vorgeschlagen.
/// Liest die Sperrliste bei jedem Aufruf, damit eine neue oder aufgehobene Sperre sofort gilt.
/// </summary>
public sealed class BlockedSourceSuggestions(SourceBlockRepository blocks) : ISourceSuggestionFilter
{
    private readonly SourceBlockRepository _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));

    /// <inheritdoc />
    public bool Allows(SourceType type, string normalizedValue) =>
        !SourceBlocklist.Load(_blocks).IsBlocked(new Source { Type = type, Value = normalizedValue });
}
