using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>Prüft, ob eine Adresse erreichbar ist und zum Typ passt (Feed lesbar, Seite liefert HTML).</summary>
public interface ISourceProbe
{
    /// <summary>Prüft <paramref name="url"/> für <paramref name="type"/> (<c>FEED</c> oder <c>PAGE_WATCH</c>).</summary>
    Task<ProbeResult> ProbeAsync(SourceType type, string url, CancellationToken cancellationToken = default);
}
