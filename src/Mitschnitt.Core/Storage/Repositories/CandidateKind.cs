namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Art eines Kandidaten (<c>candidates.kind</c>).</summary>
public enum CandidateKind
{
    /// <summary>Werkzeug.</summary>
    Tool,

    /// <summary>Modell.</summary>
    Model,

    /// <summary>Forschung.</summary>
    Research,

    /// <summary>Ankündigung.</summary>
    Announcement,

    /// <summary>Projekt-Vorstellung.</summary>
    Showcase,

    /// <summary>Sonstiges.</summary>
    Other,
}
