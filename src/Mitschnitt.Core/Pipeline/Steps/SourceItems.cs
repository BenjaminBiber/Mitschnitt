using System.Text.Json;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline.Steps;

/// <summary>
/// Gemeinsames der Sammelschritte: Element-Checkpoint <c>source:&lt;id&gt;</c> je Quelle mit Ergebnis <c>{"found":n}</c>,
/// Speichern der Fundstücke samt Cursor und der Hinweis bei einer ausgefallenen Quelle.
/// </summary>
public static class SourceItems
{
    /// <summary><c>item_key</c> einer Quelle.</summary>
    public static string Key(Source source) => $"source:{source.Id}";

    /// <summary><c>item_key</c> des Suchauftrags eines Themenkanals.</summary>
    public static string Key(Channel channel) => $"channel:{channel.Id}";

    /// <summary>Kennung der Quelle aus einem <c>item_key</c> <c>source:&lt;id&gt;</c>; null bei anderen Elementen.</summary>
    public static long? ParseKey(string? itemKey) =>
        itemKey is not null
        && itemKey.StartsWith("source:", StringComparison.Ordinal)
        && long.TryParse(itemKey.AsSpan("source:".Length), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id)
            ? id
            : null;

    /// <summary>Name der Quelle in Hinweisen.</summary>
    public static string Label(Source source) =>
        string.IsNullOrWhiteSpace(source.Label) ? $"{source.Type} {source.Value}" : source.Label;

    /// <summary>Hinweis für eine ausgefallene Quelle.</summary>
    public static string FailureNote(Source source, string reason) => $"Quelle „{Label(source)}“ ausgefallen: {reason}";

    /// <summary>Hinweis für eine Quelle, die wegen der Sperrliste nicht abgefragt wird.</summary>
    public static string BlockedNote(Source source, SourceBlock block) =>
        $"Quelle „{Label(source)}“ übersprungen: {SourceBlocklist.Display(block)} ist gesperrt.";

    /// <summary>
    /// Lässt gesperrte Quellen weg (Sperrliste, spec.md › FR-059); je übersprungene Quelle ein Hinweis, wenn
    /// <paramref name="context"/> gesetzt ist. Mit <paramref name="scope"/> fallen auch Quellen ohne aktiven Kanal weg.
    /// </summary>
    public static List<Source> WithoutBlocked(IEnumerable<Source> targets, SourceBlocklist blocklist, RunStepContext? context, ChannelScope? scope = null)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(blocklist);
        var kept = new List<Source>();
        foreach (var source in targets.Where(s => scope is null || scope.ServesAny(s.Id)))
        {
            if (blocklist.Match(source) is { } block)
            {
                context?.AddNote(BlockedNote(source, block));
                continue;
            }

            kept.Add(source);
        }

        return kept;
    }

    /// <summary>Ergebnis eines erledigten Elements: Zahl der gelieferten Fundstücke.</summary>
    public static string Output(int found) => JsonSerializer.Serialize(new { found });

    /// <summary>Zahl der gelieferten Fundstücke aus einem Element-Ergebnis; null ohne erledigtes Element.</summary>
    public static int? Found(string? output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(output);
            return document.RootElement.TryGetProperty("found", out var found) && found.TryGetInt32(out var count) ? count : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Speichert neue Fundstücke und hält Cursor und Abrufzeit an der Quelle fest.</summary>
    /// <returns>Erledigtes Element mit der Zahl gelieferter Fundstücke.</returns>
    public static StepResult Store(
        SourceRepository sources, FindingRepository findings, Source source, IReadOnlyList<Finding> items, string? cursor, DateTimeOffset now)
    {
        foreach (var finding in items)
        {
            findings.AddIfNew(finding);
        }

        sources.RecordFetch(source.Id, cursor, now, null);
        return StepResult.Done(Output(items.Count));
    }

    /// <summary>Hält den Fehler an der Quelle fest (Cursor bleibt) und meldet ihn als Hinweis des Laufs.</summary>
    public static StepResult Fail(RunStepContext context, SourceRepository sources, Source source, string reason, DateTimeOffset now)
    {
        sources.RecordFetch(source.Id, source.Cursor, now, reason);
        context.AddNote(FailureNote(source, reason));
        return StepResult.Failed(reason);
    }
}
