namespace Mitschnitt.Core.Sources;

/// <summary>Ermittelt die Vorschaubild-URL einer Quellseite.</summary>
public interface IPreviewImageResolver
{
    /// <summary>
    /// Liest den HTML-Kopf der Seite und liefert die absolute URL von <c>og:image</c> bzw. <c>twitter:image</c>;
    /// <c>null</c>, wenn die Seite nicht abrufbar ist oder kein geeignetes Bild angibt. Das Bild selbst wird nicht geladen.
    /// </summary>
    Task<Uri?> ResolveAsync(Uri pageUrl, CancellationToken cancellationToken = default);
}
