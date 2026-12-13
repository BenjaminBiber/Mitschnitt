using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Selection;

/// <summary>Aktualität nach research.md › R14: ohne Datum nie zu alt, Tipps ausgenommen.</summary>
public static class FreshnessFilter
{
    /// <summary>
    /// true, wenn <paramref name="publishedAt"/> bekannt ist und mehr als <paramref name="maxAgeDays"/> × 24 Stunden vor
    /// <paramref name="now"/> liegt.
    /// </summary>
    public static bool IsTooOld(DateTimeOffset? publishedAt, DateTimeOffset now, int maxAgeDays) =>
        publishedAt is { } value && now - value > TimeSpan.FromDays(maxAgeDays);

    /// <summary>Wie <see cref="IsTooOld(DateTimeOffset?, DateTimeOffset, int)"/>; ein unlesbares Datum gilt als fehlend.</summary>
    public static bool IsTooOld(string? publishedAt, DateTimeOffset now, int maxAgeDays) =>
        DateTimeOffset.TryParse(publishedAt, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal, out var value)
        && IsTooOld(value, now, maxAgeDays);

    /// <summary>true, wenn das Fundstück zu alt ist; Tipps (<see cref="FetchPath.Tip"/> oder ohne Quelle) nie.</summary>
    public static bool IsTooOld(Finding finding, DateTimeOffset now, int maxAgeDays) =>
        !IsTip(finding) && IsTooOld(finding.PublishedAt, now, maxAgeDays);

    /// <summary>Lässt nur Fundstücke durch, die nicht zu alt sind.</summary>
    public static IEnumerable<Finding> Fresh(IEnumerable<Finding> findings, DateTimeOffset now, int maxAgeDays) =>
        findings.Where(finding => !IsTooOld(finding, now, maxAgeDays));

    private static bool IsTip(Finding finding) => finding.FetchPath == FetchPath.Tip || finding.SourceId is null;
}
