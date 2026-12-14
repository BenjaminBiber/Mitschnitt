using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Filter vor dem Anzeigen von Quellenvorschlägen aus Katalog und Claude. Hier hängt sich eine Sperrliste ein
/// (Issue #4): gesperrte Quellen werden nicht mehr vorgeschlagen.
/// </summary>
public interface ISourceSuggestionFilter
{
    /// <summary>Ob die Quelle vorgeschlagen werden darf; <paramref name="normalizedValue"/> ist bereinigt wie in <see cref="SourceKey"/>.</summary>
    bool Allows(SourceType type, string normalizedValue);
}
