namespace Mitschnitt.Host.Abstractions;

/// <summary>Nativer Ordnerdialog der Hülle.</summary>
public interface IFolderPicker
{
    /// <summary>Zeigt den Dialog mit <paramref name="title"/>; liefert den Ordner oder <c>null</c> bei Abbruch.</summary>
    /// <exception cref="InvalidOperationException">Der Dialog ist gerade nicht verfügbar.</exception>
    Task<string?> PickFolderAsync(string title, CancellationToken cancellationToken);
}
