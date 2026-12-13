using System.Globalization;
using System.Text;

namespace Mitschnitt.Core.Delivery;

/// <summary>
/// Kopiert die MP3 einer Folge in den Ausgabeordner (spec.md › FR-036) als <c>Mitschnitt YYYY-MM-DD – &lt;Titel&gt;.mp3</c> mit
/// ID3-Titel. Im Ausgabeordner wird nie etwas gelöscht oder überschrieben: Gibt es den Namen schon, bekommt die Kopie
/// einen Zähler wie <c>(2)</c>.
/// </summary>
public static class EpisodeExporter
{
    /// <summary>Höchstlänge des Titels im Dateinamen.</summary>
    public const int MaxTitleLength = 120;

    /// <summary>Dateiname ohne Zähler; ungültige Zeichen im Titel werden entfernt, ein leerer Titel wird „Folge“.</summary>
    public static string FileName(DateOnly date, string title) =>
        $"Mitschnitt {date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} – {CleanTitle(title)}.mp3";

    /// <summary>Schreibt die Kopie und gibt ihren vollständigen Pfad zurück.</summary>
    /// <exception cref="IOException">Ausgabeordner nicht erreichbar oder Schreiben fehlgeschlagen.</exception>
    /// <exception cref="UnauthorizedAccessException">Kein Schreibrecht im Ausgabeordner.</exception>
    public static string Export(string sourceMp3, string outputFolder, DateOnly date, string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceMp3);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputFolder);
        ArgumentNullException.ThrowIfNull(title);

        var data = Id3Tag.WithTitle(File.ReadAllBytes(sourceMp3), title.Trim());
        Directory.CreateDirectory(outputFolder);
        var name = FileName(date, title);
        var stem = Path.GetFileNameWithoutExtension(name);
        for (var counter = 1; ; counter++)
        {
            var path = Path.Combine(outputFolder, counter == 1 ? name : $"{stem} ({counter.ToString(CultureInfo.InvariantCulture)}).mp3");
            try
            {
                // CreateNew schreibt nie über eine vorhandene Datei.
                using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                stream.Write(data);
                return path;
            }
            catch (IOException) when (File.Exists(path) && counter < 1000)
            {
            }
        }
    }

    /// <summary>
    /// Zeichen, die nie in den Dateinamen kommen: die unter Windows verbotenen, auf jedem System. So bleibt der Name
    /// gleich, egal wo die Folge entsteht, und die Datei lässt sich auf jedes System kopieren. Steuerzeichen kommen hinzu.
    /// </summary>
    private static readonly char[] _invalidCharacters = ['"', '<', '>', '|', ':', '*', '?', '\\', '/'];

    private static string CleanTitle(string title)
    {
        var builder = new StringBuilder(title.Length);
        foreach (var c in title)
        {
            builder.Append(_invalidCharacters.Contains(c) || char.IsControl(c) ? ' ' : c);
        }

        var cleaned = string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (cleaned.Length > MaxTitleLength)
        {
            cleaned = cleaned[..MaxTitleLength].TrimEnd();
        }

        cleaned = cleaned.TrimEnd('.', ' ');
        return cleaned.Length == 0 ? "Folge" : cleaned;
    }
}
