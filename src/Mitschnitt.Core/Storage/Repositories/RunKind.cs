namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Laufart (<c>runs.kind</c>).</summary>
public enum RunKind
{
    /// <summary>Podcast-Lauf: erzeugt eine Folge.</summary>
    Podcast,

    /// <summary>Überblicks-Lauf: sammelt direkt abfragbare Quellen und ordnet ein.</summary>
    Overview,
}
