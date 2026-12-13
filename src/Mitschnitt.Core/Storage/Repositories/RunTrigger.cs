namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Auslöser eines Laufs (<c>runs.trigger</c>).</summary>
public enum RunTrigger
{
    /// <summary>Planmäßiger Termin.</summary>
    Scheduled,

    /// <summary>Nachholen eines verpassten Termins.</summary>
    CatchUp,

    /// <summary>Vom Nutzer gestartet.</summary>
    Manual,
}
