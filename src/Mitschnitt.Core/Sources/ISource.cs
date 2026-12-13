using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>Fragt eine Quelle ab und liefert neue Fundstücke samt fortgeschriebenem Cursor.</summary>
public interface ISource
{
    /// <summary>Quellarten, die diese Implementierung bedient.</summary>
    IReadOnlyCollection<SourceType> Types { get; }

    /// <summary>
    /// Ruft die Quelle ab. Die Fundstücke tragen <see cref="Source.Id"/>, <see cref="FetchPath.Direct"/> und den
    /// Abrufzeitpunkt; der Cursor im Ergebnis ersetzt <see cref="Source.Cursor"/>. Fehler werden als Ausnahme gemeldet.
    /// </summary>
    Task<SourceFetchResult> FetchAsync(Source source, CancellationToken cancellationToken = default);
}
