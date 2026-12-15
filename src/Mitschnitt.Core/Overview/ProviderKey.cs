namespace Mitschnitt.Core.Overview;

/// <summary>
/// Anbieter einer Fundstelle: die registrierbare Domain ihrer Adresse. Unterseiten und Konten desselben Anbieters zählen
/// damit als eine Quelle (specs/002-themenkanaele/research.md › K7).
/// </summary>
public static class ProviderKey
{
    /// <summary>Zweistellige Endungen, unter denen registriert wird, und Plattformen mit einer Subdomain je Autor.</summary>
    private static readonly HashSet<string> _suffixes = new(StringComparer.Ordinal)
    {
        "co.uk", "org.uk", "ac.uk", "gov.uk", "com.au", "net.au", "org.au", "co.nz", "co.jp", "or.jp", "ac.jp", "co.kr", "co.in", "co.za",
        "com.br", "com.cn", "com.hk", "com.mx", "com.sg", "com.tr", "com.tw", "com.ua", "co.il", "co.at", "or.at", "gv.at", "ac.at",
        "substack.com", "github.io", "gitlab.io", "blogspot.com", "wordpress.com", "medium.com", "ghost.io", "tumblr.com", "beehiiv.com",
        "netlify.app", "vercel.app", "pages.dev", "web.app", "hashnode.dev", "bearblog.dev", "podigee.io",
    };

    /// <summary>Anbieter zur Adresse; bei einer unlesbaren Adresse sie selbst.</summary>
    public static string For(string url)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || uri.HostNameType != UriHostNameType.Dns)
        {
            return url.Trim();
        }

        // youtu.be führt zu denselben Videos wie youtube.com.
        var host = uri.IdnHost.ToLowerInvariant().TrimEnd('.');
        if (host == "youtu.be")
        {
            return "youtube.com";
        }

        var labels = host.Split('.');
        if (labels.Length <= 2)
        {
            return host;
        }

        var take = _suffixes.Contains(string.Join('.', labels[^2..])) ? 3 : 2;
        return string.Join('.', labels[^take..]);
    }
}
