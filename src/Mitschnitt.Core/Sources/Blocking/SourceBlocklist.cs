using System.Text.RegularExpressions;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Unveränderlicher Schnappschuss der Sperrliste (spec.md › FR-059). Eine gesperrte Domain trifft sich selbst und alle
/// Unterdomains (<c>beispiel.de</c> trifft <c>news.beispiel.de</c>, nicht <c>xbeispiel.de</c>); Konten werden auch aus
/// Adressen gelesen (<c>reddit.com/r/&lt;s&gt;</c>, <c>x.com/&lt;h&gt;</c>, <c>github.com/&lt;o&gt;</c>). Kurzlinks werden
/// nicht aufgelöst. Einstieg für Sammeln, Analyse, Quellen-Pakete, Katalog und Vorschläge.
/// </summary>
public sealed partial class SourceBlocklist
{
    private static readonly HashSet<string> XReserved = new(StringComparer.Ordinal)
    {
        "i", "home", "search", "explore", "hashtag", "intent", "share", "settings", "notifications", "messages", "compose", "login",
    };

    private static readonly HashSet<string> GithubReserved = new(StringComparer.Ordinal)
    {
        "topics", "search", "features", "marketplace", "explore", "settings", "about", "login", "join", "sponsors", "collections",
        "trending", "apps", "enterprise", "pricing", "notifications", "pulls", "issues", "codespaces", "new", "site", "security",
    };

    private readonly Dictionary<(SourceBlockKind Kind, string Value), SourceBlock> _blocks;

    /// <summary>Erstellt den Schnappschuss aus normalisierten Sperren.</summary>
    public SourceBlocklist(IEnumerable<SourceBlock> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        _blocks = [];
        foreach (var block in blocks)
        {
            _blocks[(block.Kind, block.Value)] = block;
        }

        Blocks = [.. _blocks.Values.OrderBy(b => b.Kind).ThenBy(b => b.Value, StringComparer.Ordinal)];
    }

    /// <summary>Leere Sperrliste.</summary>
    public static SourceBlocklist Empty { get; } = new([]);

    /// <summary>Alle Sperren nach Art und Wert.</summary>
    public IReadOnlyList<SourceBlock> Blocks { get; }

    /// <summary>Ob nichts gesperrt ist.</summary>
    public bool IsEmpty => _blocks.Count == 0;

    /// <summary>Aktueller Stand aus <paramref name="repository"/>; ohne Repository leer.</summary>
    public static SourceBlocklist Load(SourceBlockRepository? repository) => repository is null ? Empty : new(repository.List());

    /// <summary>Treffende Sperre für eine Art und einen (auch nicht normalisierten) Wert oder null.</summary>
    public SourceBlock? Match(SourceBlockKind kind, string? value)
    {
        if (IsEmpty || string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (kind == SourceBlockKind.Domain)
        {
            return MatchHost(SourceBlockNormalizer.Domain(value));
        }

        var name = value.Trim().TrimStart('@').ToLowerInvariant();
        if (kind == SourceBlockKind.Subreddit)
        {
            name = name.TrimStart('/');
            name = name.StartsWith("r/", StringComparison.Ordinal) ? name[2..] : name;
        }

        return _blocks.GetValueOrDefault((kind, name.TrimEnd('/')));
    }

    /// <summary>Ob Art und Wert gesperrt sind.</summary>
    public bool IsBlocked(SourceBlockKind kind, string? value) => Match(kind, value) is not null;

    /// <summary>Treffende Sperre für eine Adresse (Domain oder Konto im Pfad) oder null.</summary>
    public SourceBlock? Match(Uri? url)
    {
        if (IsEmpty || url is null || !url.IsAbsoluteUri || url.Scheme is not ("http" or "https"))
        {
            return null;
        }

        var host = SourceBlockNormalizer.Host(url);
        if (host is null)
        {
            return null;
        }

        if (MatchHost(host) is { } domain)
        {
            return domain;
        }

        var (kind, account) = AccountOf(host, url);
        return account is null ? null : _blocks.GetValueOrDefault((kind, account));
    }

    /// <summary>Treffende Sperre für eine Adresse als Text oder null; kein gültiger http(s)-Link trifft nie.</summary>
    public SourceBlock? MatchUrl(string? url) =>
        !IsEmpty && Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) ? Match(uri) : null;

    /// <summary>Ob eine Adresse gesperrt ist.</summary>
    public bool IsBlockedUrl(string? url) => MatchUrl(url) is not null;

    /// <summary>
    /// Treffende Sperre für eine Quelle oder null: Subreddit, X-Konto, Domain der Feed- oder Seitenadresse sowie die Domain,
    /// über die der Typ abgefragt wird (z. B. <c>reddit.com</c>, <c>x.com</c>, <c>github.com</c>, <c>youtube.com</c>).
    /// </summary>
    public SourceBlock? Match(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (IsEmpty)
        {
            return null;
        }

        var own = source.Type switch
        {
            SourceType.Reddit => Match(SourceBlockKind.Subreddit, source.Value),
            SourceType.XAccount => Match(SourceBlockKind.XAccount, source.Value),
            SourceType.Feed or SourceType.PageWatch => MatchUrl(source.Value),
            _ => null,
        };
        return own ?? KnownHosts(source.Type).Select(MatchHost).FirstOrDefault(b => b is not null);
    }

    /// <summary>Ob eine Quelle gesperrt ist.</summary>
    public bool IsBlocked(Source source) => Match(source) is not null;

    /// <summary>
    /// Treffende Sperre für ein Fundstück oder null: seine Adresse, seine Quelle, bei X der Absender und bei Reddit und X
    /// die Links im Text (verlinkter Beitrag bzw. expandierte Adresse).
    /// </summary>
    public SourceBlock? Match(Finding finding, Source? source = null)
    {
        ArgumentNullException.ThrowIfNull(finding);
        if (IsEmpty)
        {
            return null;
        }

        if (MatchUrl(finding.Url) is { } byUrl)
        {
            return byUrl;
        }

        if (source is not null && Match(source) is { } bySource)
        {
            return bySource;
        }

        var isX = finding.FetchPath == FetchPath.XApi || source?.Type is SourceType.XAccount or SourceType.XSearch;
        var isReddit = finding.FetchPath == FetchPath.RedditApi || source?.Type == SourceType.Reddit;
        if (isX && Match(SourceBlockKind.XAccount, finding.Author) is { } byAuthor)
        {
            return byAuthor;
        }

        if (source?.Type == SourceType.GithubSearch && Match(SourceBlockKind.GithubOwner, finding.Author) is { } byOwner)
        {
            return byOwner;
        }

        return isX || isReddit ? LinksIn(finding.Text).Select(MatchUrl).FirstOrDefault(b => b is not null) : null;
    }

    /// <summary>Gesperrte Domains, z. B. für Abrufverbote im Claude-Aufruf.</summary>
    public IReadOnlyList<string> Domains() => [.. Blocks.Where(b => b.Kind == SourceBlockKind.Domain).Select(b => b.Value)];

    /// <summary>Alle Sperren als Text für den Prompt: Domains, Konten als Adresse (<c>x.com/&lt;h&gt;</c> usw.).</summary>
    public IReadOnlyList<string> PromptEntries() => [.. Blocks.Select(Display)];

    /// <summary>Sperre als Adresse bzw. Domain, z. B. <c>reddit.com/r/localllama</c>.</summary>
    public static string Display(SourceBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        return block.Kind switch
        {
            SourceBlockKind.XAccount => $"x.com/{block.Value}",
            SourceBlockKind.Subreddit => $"reddit.com/r/{block.Value}",
            SourceBlockKind.GithubOwner => $"github.com/{block.Value}",
            _ => block.Value,
        };
    }

    /// <summary>Domains, über die eine Quellenart abgefragt wird.</summary>
    public static IReadOnlyList<string> KnownHosts(SourceType type) => type switch
    {
        SourceType.HnStories or SourceType.HnShow => ["news.ycombinator.com"],
        SourceType.GithubSearch => ["github.com"],
        SourceType.YoutubeChannel => ["youtube.com"],
        SourceType.Reddit => ["reddit.com"],
        SourceType.XAccount or SourceType.XSearch => ["x.com", "twitter.com"],
        _ => [],
    };

    /// <summary>Konto im Pfad einer Adresse von Reddit, X oder GitHub; sonst kein Konto.</summary>
    public static (SourceBlockKind Kind, string? Account) AccountOf(string host, Uri url)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(url);
        var segments = url.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => Uri.UnescapeDataString(s).ToLowerInvariant()).ToArray();
        if (IsHost(host, "reddit.com"))
        {
            return (SourceBlockKind.Subreddit, segments.Length >= 2 && segments[0] == "r" ? segments[1] : null);
        }

        if (IsHost(host, "x.com") || IsHost(host, "twitter.com"))
        {
            return (SourceBlockKind.XAccount, segments.Length >= 1 && !XReserved.Contains(segments[0]) ? segments[0].TrimStart('@') : null);
        }

        if (host == "github.com")
        {
            var index = segments.Length >= 2 && segments[0] is "orgs" or "users" ? 1 : 0;
            return (SourceBlockKind.GithubOwner, segments.Length > index && !GithubReserved.Contains(segments[index]) ? segments[index] : null);
        }

        return (SourceBlockKind.Domain, null);
    }

    private SourceBlock? MatchHost(string? host)
    {
        if (host is null)
        {
            return null;
        }

        // beispiel.de, dann jede übergeordnete Domain (news.beispiel.de → beispiel.de → de).
        for (var candidate = host; ; )
        {
            if (_blocks.TryGetValue((SourceBlockKind.Domain, candidate), out var block))
            {
                return block;
            }

            var dot = candidate.IndexOf('.', StringComparison.Ordinal);
            if (dot < 0)
            {
                return null;
            }

            candidate = candidate[(dot + 1)..];
        }
    }

    private static bool IsHost(string host, string domain) =>
        host == domain || host.EndsWith("." + domain, StringComparison.Ordinal);

    private static IEnumerable<string> LinksIn(string? text) =>
        string.IsNullOrEmpty(text) ? [] : LinkPattern().Matches(text).Select(m => m.Value.TrimEnd('.', ',', ';', ':', '!', '?'));

    [GeneratedRegex(@"https?://[^\s<>""'()\[\]]+", RegexOptions.IgnoreCase)]
    private static partial Regex LinkPattern();
}
