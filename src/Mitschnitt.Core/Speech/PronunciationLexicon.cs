using System.Text.RegularExpressions;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Speech;

/// <summary>
/// Ersetzt Begriffe durch ihre Sprechform (Research R8). Gilt nur für den an den Sprachdienst
/// gesendeten Text; Skript und Anzeige behalten die Originalschreibweise.
/// </summary>
public sealed class PronunciationLexicon
{
    private readonly Dictionary<string, string> _spoken;
    private readonly Regex? _pattern;

    /// <summary>Erzeugt das Lexikon aus den eingeschalteten Einträgen.</summary>
    public PronunciationLexicon(IEnumerable<Pronunciation> entries)
    {
        _spoken = entries
            .Where(e => e.Enabled && !string.IsNullOrWhiteSpace(e.Term))
            .GroupBy(e => e.Term, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Spoken, StringComparer.Ordinal);
        if (_spoken.Count == 0)
            return;

        // Längere Begriffe zuerst, damit „Claude Code“ vor „Claude“ greift; nur ganze Wörter, Groß-/Kleinschreibung beachtet.
        // Eine angehängte Versionsnummer gehört nicht zum Wort: „Qwen3“ und „Qwen2.5“ greifen wie „Qwen“.
        var alternatives = _spoken.Keys.OrderByDescending(t => t.Length).Select(Regex.Escape);
        _pattern = new Regex(@"(?<![\p{L}\p{N}_])(?:" + string.Join("|", alternatives) + @")(?![\p{L}_])", RegexOptions.CultureInvariant);
    }

    /// <summary>Leeres Lexikon.</summary>
    public static PronunciationLexicon Empty { get; } = new([]);

    /// <summary>Text mit Sprechformen.</summary>
    public string Apply(string text) => _pattern is null ? text : _pattern.Replace(text, m => _spoken[m.Value]);
}
