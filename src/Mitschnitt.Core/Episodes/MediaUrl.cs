using Mitschnitt.Core.Bridge;

namespace Mitschnitt.Core.Episodes;

/// <summary>Adressen und Pfade der Audiodateien unter <c>media/</c> bzw. <c>https://media.mitschnitt.invalid/</c> (research.md › R13).</summary>
public static class MediaUrl
{
    /// <summary>
    /// URL zu einem relativen Pfad unter <c>media/</c>, Segmente kodiert; null bei leerem, absolutem
    /// oder aus dem Medienordner herausführendem Pfad.
    /// </summary>
    public static string? For(string? relativePath)
    {
        var segments = Segments(relativePath);
        return segments is null ? null : $"https://{BridgeOrigins.MediaHost}/" + string.Join('/', segments.Select(Uri.EscapeDataString));
    }

    /// <summary>Vollständiger Pfad im Medienordner oder null wie bei <see cref="For"/>.</summary>
    public static string? FullPath(string mediaFolder, string? relativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaFolder);
        var segments = Segments(relativePath);
        return segments is null ? null : Path.Combine([mediaFolder, .. segments]);
    }

    private static string[]? Segments(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath) || relativePath.Contains(':'))
        {
            return null;
        }

        var segments = relativePath.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || segments.Any(s => s is "." or ".."))
        {
            return null;
        }

        // Ein vorangestelltes „media/“ ist der Medienordner selbst und gehört nicht zur URL.
        return string.Equals(segments[0], "media", StringComparison.OrdinalIgnoreCase) && segments.Length > 1 ? segments[1..] : segments;
    }
}
