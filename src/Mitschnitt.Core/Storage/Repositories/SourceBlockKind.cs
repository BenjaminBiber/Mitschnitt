namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Art einer Sperre (<c>source_blocks.kind</c>).</summary>
public enum SourceBlockKind
{
    /// <summary>Domain einschließlich aller Unterdomains.</summary>
    Domain,

    /// <summary>X-Konto ohne <c>@</c>.</summary>
    XAccount,

    /// <summary>Subreddit ohne <c>r/</c>.</summary>
    Subreddit,

    /// <summary>GitHub-Nutzer oder -Organisation.</summary>
    GithubOwner,
}
