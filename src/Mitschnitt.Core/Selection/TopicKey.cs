using System.Text.RegularExpressions;

namespace Mitschnitt.Core.Selection;

/// <summary>Schlüssel, über den Fundstücke zum selben Thema zusammenfinden (research.md › R14).</summary>
public static partial class TopicKey
{
    private static readonly HashSet<string> TrackingParameters = new(StringComparer.OrdinalIgnoreCase) { "fbclid", "gclid", "ref" };

    /// <summary>
    /// Bildet den Schlüssel: ein GitHub-Repo-Link im <paramref name="text"/> hat Vorrang, sonst gilt <paramref name="url"/>.
    /// </summary>
    public static string For(string url, string? text = null)
    {
        var repoLink = text is null ? null : GithubRepoInText().Match(text);
        return repoLink is { Success: true } ? KeyFor(repoLink.Value) : KeyFor(url);
    }

    private static string KeyFor(string raw)
    {
        var trimmed = raw.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return trimmed;
        }

        var host = uri.Host.ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal))
        {
            host = host[4..];
        }

        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var query = ParseQuery(uri.Query);

        if (host == "github.com" && segments.Length >= 2)
        {
            var repo = segments[1].ToLowerInvariant();
            if (repo.EndsWith(".git", StringComparison.Ordinal))
            {
                repo = repo[..^4];
            }

            return $"github:{segments[0].ToLowerInvariant()}/{repo}";
        }

        if (host == "arxiv.org" && segments.Length >= 2 && segments[0] is "abs" or "pdf")
        {
            var id = segments[1].EndsWith(".pdf", StringComparison.Ordinal) ? segments[1][..^4] : segments[1];
            return $"arxiv:{ArxivVersion().Replace(id, string.Empty)}";
        }

        if (host == "youtu.be" && segments.Length >= 1)
        {
            return $"yt:{segments[0]}";
        }

        if (host is "youtube.com" or "m.youtube.com")
        {
            var video = query.FirstOrDefault(p => p.Name == "v").Value
                ?? (segments.Length >= 2 && segments[0] == "shorts" ? segments[1] : null);
            if (!string.IsNullOrEmpty(video))
            {
                return $"yt:{video}";
            }
        }

        var kept = query
            .Where(p => !p.Name.StartsWith("utm_", StringComparison.OrdinalIgnoreCase) && !TrackingParameters.Contains(p.Name))
            .Select(p => p.Raw);
        var queryText = string.Join('&', kept);
        var path = uri.AbsolutePath.TrimEnd('/');
        var authority = uri.IsDefaultPort ? uri.Host.ToLowerInvariant() : $"{uri.Host.ToLowerInvariant()}:{uri.Port}";
        return $"{uri.Scheme}://{authority}{path}{(queryText.Length > 0 ? "?" + queryText : string.Empty)}";
    }

    private static List<(string Name, string? Value, string Raw)> ParseQuery(string query) =>
        query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part =>
            {
                var index = part.IndexOf('=');
                var name = Uri.UnescapeDataString(index < 0 ? part : part[..index]);
                var value = index < 0 ? null : Uri.UnescapeDataString(part[(index + 1)..]);
                return (name, value, part);
            })
            .ToList();

    [GeneratedRegex(@"https?://(?:www\.)?github\.com/[\w.-]+/[\w.-]+", RegexOptions.IgnoreCase)]
    private static partial Regex GithubRepoInText();

    [GeneratedRegex(@"v\d+$")]
    private static partial Regex ArxivVersion();
}
