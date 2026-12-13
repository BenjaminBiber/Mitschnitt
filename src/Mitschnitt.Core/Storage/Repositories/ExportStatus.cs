namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Ergebnis des Exports einer Folge (<c>episodes.export_status</c>).</summary>
public enum ExportStatus
{
    /// <summary>Exportiert.</summary>
    Exported,

    /// <summary>Fehlgeschlagen, Grund in den Hinweisen.</summary>
    Failed,
}
