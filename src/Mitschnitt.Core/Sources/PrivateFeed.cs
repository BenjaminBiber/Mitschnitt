namespace Mitschnitt.Core.Sources;

/// <summary>
/// Private Feeds für bezahlte Newsletter (research.md › R17): Die Quelle ist vom Typ <c>FEED</c>, ihr Wert aber nur der
/// Verweis <c>privat:&lt;id&gt;</c>. Die persönliche Feed-Adresse enthält ein Geheimnis des Abonnenten und liegt im
/// geschützten Speicher unter <c>feed:&lt;id&gt;</c>, nie in der Datenbank, in Logs, Laufhinweisen oder der Oberfläche.
/// </summary>
public static class PrivateFeed
{
    /// <summary>Anfang des Verweises in <c>sources.value</c>.</summary>
    public const string Prefix = "privat:";

    /// <summary>Ersatztext für die Adresse in Meldungen.</summary>
    public const string Placeholder = "(private Adresse)";

    /// <summary>Meldung, wenn das Geheimnis zum Verweis fehlt.</summary>
    public const string MissingMessage = "Adresse des privaten Feeds fehlt – bitte unter Quellen neu eintragen.";

    private const string SecretPrefix = "feed:";

    /// <summary>Neuer, zufälliger Verweis.</summary>
    public static string NewReference() => Prefix + Guid.NewGuid().ToString("N");

    /// <summary>Ob der Wert ein Verweis auf einen privaten Feed ist.</summary>
    public static bool IsReference(string? value) =>
        value is not null && value.StartsWith(Prefix, StringComparison.Ordinal) && value.Length > Prefix.Length;

    /// <summary>Dienstname im Schlüsselspeicher zum Verweis.</summary>
    /// <exception cref="ArgumentException">Kein Verweis.</exception>
    public static string SecretService(string reference) =>
        IsReference(reference)
            ? SecretPrefix + reference[Prefix.Length..]
            : throw new ArgumentException("Kein Verweis auf einen privaten Feed.", nameof(reference));

    /// <summary>Ersetzt die Adresse (auch URL-kodiert und ohne Schema) in einem Text durch <see cref="Placeholder"/>.</summary>
    public static string Redact(string? text, string? url)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(url))
        {
            return text ?? "";
        }

        var result = text;
        foreach (var form in Forms(url))
        {
            result = result.Replace(form, Placeholder, StringComparison.OrdinalIgnoreCase);
        }

        return result;
    }

    /// <summary>Nur der Host der Adresse (z. B. <c>beispiel.substack.com</c>) für die Anzeige, sonst null.</summary>
    public static string? Host(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host) ? uri.Host : null;

    private static IEnumerable<string> Forms(string url)
    {
        var forms = new List<string> { url, Uri.EscapeDataString(url) };
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            forms.Add(uri.AbsoluteUri);
            forms.Add(uri.GetComponents(UriComponents.AbsoluteUri & ~UriComponents.Scheme, UriFormat.UriEscaped).TrimStart('/'));
            if (!string.IsNullOrEmpty(uri.Query))
            {
                forms.Add(uri.Query.TrimStart('?'));
            }

            if (uri.AbsolutePath.Length > 1)
            {
                forms.Add(uri.AbsolutePath + uri.Query);
            }
        }

        return forms.Where(f => f.Length >= 4).Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(f => f.Length);
    }
}
