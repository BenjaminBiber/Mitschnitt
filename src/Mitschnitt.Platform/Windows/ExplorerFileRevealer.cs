using System.ComponentModel;
using System.Diagnostics;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Platform.Windows;

/// <summary>Zeigt eine Datei im Explorer (<c>explorer.exe /select,"&lt;Pfad&gt;"</c>).</summary>
public sealed class ExplorerFileRevealer : IFileRevealer
{
    /// <inheritdoc />
    public void Reveal(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        // Der Explorer erwartet /select,"<Pfad>" in genau dieser Schreibweise, daher kein ArgumentList.
        var arguments = File.Exists(path) ? $"/select,\"{path}\"" : $"\"{path}\"";
        var start = new ProcessStartInfo("explorer.exe", arguments) { UseShellExecute = false };
        try
        {
            using var _ = Process.Start(start);
        }
        catch (Win32Exception ex)
        {
            throw new InvalidOperationException("Der Explorer konnte nicht geöffnet werden.", ex);
        }
    }
}
