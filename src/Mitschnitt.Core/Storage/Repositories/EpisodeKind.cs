namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Art einer Folge (<c>episodes.kind</c>).</summary>
public enum EpisodeKind
{
    /// <summary>Volle Folge.</summary>
    Full,

    /// <summary>Kurzfolge mit höchstens zwei Themen.</summary>
    Short,

    /// <summary>Flaute, ohne Audio.</summary>
    Nothing,
}
