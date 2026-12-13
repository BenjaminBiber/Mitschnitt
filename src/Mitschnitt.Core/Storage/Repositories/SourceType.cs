namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Art einer Quelle (<c>sources.type</c>).</summary>
public enum SourceType
{
    /// <summary>Hacker-News-Stories ab Mindestpunkten.</summary>
    HnStories,

    /// <summary>Show HN.</summary>
    HnShow,

    /// <summary>GitHub-Suche.</summary>
    GithubSearch,

    /// <summary>YouTube-Kanal.</summary>
    YoutubeChannel,

    /// <summary>RSS- oder Atom-Feed.</summary>
    Feed,

    /// <summary>Beobachtete Seite.</summary>
    PageWatch,

    /// <summary>Subreddit.</summary>
    Reddit,

    /// <summary>X-Account.</summary>
    XAccount,

    /// <summary>X-Suche.</summary>
    XSearch,
}
