using System.Text.RegularExpressions;

namespace Mitschnitt.Core.Speech;

/// <summary>
/// Teilt den Dialog in Abschnitte von höchstens <see cref="MaxChunkChars"/> Zeichen an Sprecherwechseln
/// (Research R8). Nur ein Beitrag, der allein zu lang ist, wird an Satzgrenzen (notfalls an Leerzeichen) geteilt.
/// </summary>
public static partial class ScriptChunker
{
    /// <summary>Höchstlänge eines Abschnitts in Zeichen (Regiehinweise zählen mit).</summary>
    public const int MaxChunkChars = 2000;

    /// <summary>Teilt die Redebeiträge in Abschnitte.</summary>
    public static IReadOnlyList<IReadOnlyList<DialogueTurn>> Split(IEnumerable<DialogueTurn> turns, int maxChars = MaxChunkChars)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxChars, 1);
        var chunks = new List<IReadOnlyList<DialogueTurn>>();
        var current = new List<DialogueTurn>();
        var length = 0;

        foreach (var turn in turns.Where(t => !string.IsNullOrWhiteSpace(t.Text)).SelectMany(t => SplitTurn(t, maxChars)))
        {
            if (current.Count > 0 && length + turn.Text.Length > maxChars)
            {
                chunks.Add(current);
                current = [];
                length = 0;
            }

            current.Add(turn);
            length += turn.Text.Length;
        }

        if (current.Count > 0)
            chunks.Add(current);
        return chunks;
    }

    private static IEnumerable<DialogueTurn> SplitTurn(DialogueTurn turn, int maxChars)
    {
        var text = turn.Text.Trim();
        if (text.Length <= maxChars)
        {
            yield return turn with { Text = text };
            yield break;
        }

        var part = "";
        foreach (var piece in Pieces(text, maxChars))
        {
            var joined = part.Length == 0 ? piece : part + " " + piece;
            if (joined.Length > maxChars)
            {
                yield return turn with { Text = part };
                part = piece;
            }
            else
            {
                part = joined;
            }
        }

        if (part.Length > 0)
            yield return turn with { Text = part };
    }

    // Sätze; ein Satz über der Grenze wird an Leerzeichen und ein überlanges Wort hart geteilt.
    private static IEnumerable<string> Pieces(string text, int maxChars)
    {
        foreach (var sentence in SentenceEnd().Split(text).Where(s => s.Length > 0))
        {
            if (sentence.Length <= maxChars)
            {
                yield return sentence;
                continue;
            }

            foreach (var word in sentence.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                for (var i = 0; i < word.Length; i += maxChars)
                    yield return word.Substring(i, Math.Min(maxChars, word.Length - i));
            }
        }
    }

    [GeneratedRegex(@"(?<=[.!?…])\s+")]
    private static partial Regex SentenceEnd();
}
