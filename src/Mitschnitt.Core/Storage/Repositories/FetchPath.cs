namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Weg, auf dem ein Fundstück geholt wurde (<c>findings.fetch_path</c>).</summary>
public enum FetchPath
{
    /// <summary>Direkter Abruf.</summary>
    Direct,

    /// <summary>Websuche.</summary>
    WebSearch,

    /// <summary>X-API.</summary>
    XApi,

    /// <summary>Reddit-API.</summary>
    RedditApi,

    /// <summary>Tipp des Nutzers.</summary>
    Tip,
}
