using System.Text.RegularExpressions;
using Mitschnitt.Core.Settings;

namespace Mitschnitt.Core.Speech;

/// <summary>
/// Nachbearbeitung des Dialogskripts (research.md › R14, portiert aus Biber-News <c>core/dialogue</c>): erlaubte
/// Regiehinweise nach Sprechweise begrenzen, führende Begrüßungen entfernen, an Sprecherwechseln aufs Zeichenbudget
/// kürzen und mit dem Schlusssatz <see cref="ClosingSentence"/> enden; der Schlussblock bleibt nur bei Vorschlägen.
/// </summary>
public static partial class ScriptPostProcessor
{
    /// <summary>Höchstlänge des Hooks von Stimme B, mit dem eine Folge beginnt (ohne Regiehinweise).</summary>
    public const int HookMaxChars = 200;

    /// <summary>Erlaubte Regiehinweise, englisch und klein geschrieben.</summary>
    public static IReadOnlyList<string> AllowedTags { get; } =
        ["excited", "amused", "curious", "skeptical", "thoughtful", "surprised", "laughs", "sighs"];

    /// <summary>Ab dieser Länge (normalisiert) gilt ein wiederholter Beitrag als Dublette; kurze wie „Genau.“ dürfen sich wiederholen.</summary>
    public const int RepeatMinChars = 40;

    /// <summary>Letzter Beitrag jeder Folge.</summary>
    public static DialogueTurn ClosingSentence { get; } = new(DialogueSpeaker.B, "Die Links findest du in der App.");

    private static readonly string[] GreetingStarts =
        ["hallo", "hi ", "hey", "willkommen", "herzlich willkommen", "guten morgen", "guten tag", "guten abend", "schön, dass"];

    /// <summary>Höchstzahl der Regiehinweise je Beitrag: lebhaft 2, natürlich 1, neutral 0.</summary>
    public static int MaxTags(SpeechStyle style) => style switch
    {
        SpeechStyle.Lively => 2,
        SpeechStyle.Natural => 1,
        _ => 0,
    };

    /// <summary>Summe der Zeichen aller Beiträge – das Maß für das Zeichenbudget.</summary>
    public static int Chars(IEnumerable<DialogueTurn> turns) => turns.Sum(t => t.Text.Length);

    /// <summary>
    /// Lässt nur erlaubte Regiehinweise stehen, klein geschrieben und höchstens <paramref name="maxTags"/> je Text;
    /// jede andere eckige Klammer fällt samt Inhalt weg.
    /// </summary>
    public static string CleanTags(string text, int maxTags)
    {
        var kept = 0;
        var cleaned = TagPattern().Replace(text, match =>
        {
            var tag = match.Groups[1].Value.Trim().ToLowerInvariant();
            if (!AllowedTags.Contains(tag) || kept >= maxTags)
            {
                return " ";
            }

            kept++;
            return $"[{tag}]";
        });
        return SpacePattern().Replace(cleaned, " ").Trim();
    }

    /// <summary>Entfernt alle Regiehinweise und eckigen Klammern.</summary>
    public static string StripTags(string text) => CleanTags(text, 0);

    /// <summary>Ein Beitrag ist eine Begrüßung, wenn er mit einer Grußformel beginnt oder den Namen der App nennt.</summary>
    public static bool IsGreeting(DialogueTurn turn)
    {
        var text = StripTags(turn.Text).ToLowerInvariant();
        return GreetingStarts.Any(start => text.StartsWith(start, StringComparison.Ordinal)) || text.Contains("mitschnitt", StringComparison.Ordinal);
    }

    /// <summary>
    /// Prüft den Anfang: ein Hook von B ohne Begrüßung mit höchstens <see cref="HookMaxChars"/> Zeichen. Liefert einen
    /// Satz für den Korrekturaufruf oder null.
    /// </summary>
    public static string? OpeningProblem(IReadOnlyList<DialogueTurn> turns)
    {
        if (turns.Count == 0)
        {
            return "Der Dialog ist leer. Beginne mit einem Hook von Sprecher B.";
        }

        var first = turns[0];
        if (first.Speaker != DialogueSpeaker.B)
        {
            return "Der Dialog beginnt mit Sprecher A. Beginne stattdessen mit einem Hook von Sprecher B.";
        }

        if (IsGreeting(first))
        {
            return "Der Dialog beginnt mit einer Begrüßung. Beginne stattdessen ohne Begrüßung mit einem Hook von Sprecher B.";
        }

        return StripTags(first.Text).Length > HookMaxChars
            ? $"Der erste Beitrag ist zu lang. Der Hook von Sprecher B hat höchstens {HookMaxChars} Zeichen."
            : null;
    }

    /// <summary>Entfernt führende Begrüßungsbeiträge; mindestens ein Beitrag bleibt erhalten.</summary>
    public static IReadOnlyList<DialogueTurn> StripGreeting(IReadOnlyList<DialogueTurn> turns)
    {
        var start = 0;
        while (start < turns.Count - 1 && IsGreeting(turns[start]))
        {
            start++;
        }

        return start == 0 ? turns : turns.Skip(start).ToList();
    }

    /// <summary>
    /// Kürzt einen zu langen Dialog vom Ende her an einem Sprecherwechsel: übrig bleibt der längste Anfang, dessen
    /// letzter Beitrag von der anderen Stimme als <paramref name="closing"/> stammt und der mit ihm ins Budget passt;
    /// danach folgt <paramref name="closing"/>. Ein Dialog innerhalb des Budgets bleibt unverändert.
    /// </summary>
    public static IReadOnlyList<DialogueTurn> Trim(IReadOnlyList<DialogueTurn> turns, int maxChars, DialogueTurn closing)
    {
        if (Chars(turns) <= maxChars)
        {
            return turns;
        }

        var room = maxChars - closing.Text.Length;
        var cut = 0;
        var chars = 0;
        for (var i = 0; i < turns.Count; i++)
        {
            chars += turns[i].Text.Length;
            if (chars > room)
            {
                break;
            }

            if (turns[i].Speaker != closing.Speaker)
            {
                cut = i + 1;
            }
        }

        return [.. turns.Take(cut), closing];
    }

    /// <summary>
    /// Entfernt wiederholte Beiträge (Issue #6): einen Dialogbeitrag, der einem früheren gleicht, und einen Eintrag des
    /// Schlussblocks, der einem Dialogbeitrag oder früheren Eintrag gleicht. Verglichen wird ohne Regiehinweise,
    /// Satzzeichen und Groß-/Kleinschreibung, erst ab <see cref="RepeatMinChars"/> Zeichen.
    /// </summary>
    public static (IReadOnlyList<DialogueTurn> Dialogue, IReadOnlyList<string> Closing, int Removed) RemoveRepeats(
        IReadOnlyList<DialogueTurn> dialogue,
        IReadOnlyList<string> closing)
    {
        ArgumentNullException.ThrowIfNull(dialogue);
        ArgumentNullException.ThrowIfNull(closing);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var removed = 0;
        bool Keep(string text)
        {
            var key = Normalize(text);
            if (key.Length < RepeatMinChars || seen.Add(key))
            {
                return true;
            }

            removed++;
            return false;
        }

        var keptDialogue = dialogue.Where(t => Keep(t.Text)).ToList();
        var keptClosing = closing.Where(Keep).ToList();
        return (keptDialogue, keptClosing, removed);
    }

    /// <summary>Zahl der Beiträge, die <see cref="RemoveRepeats"/> aus dem Entwurf entfernt.</summary>
    public static int CountRepeats(ScriptDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return RemoveRepeats(draft.Dialogue, draft.Closing).Removed;
    }

    /// <summary>
    /// Wendet die ganze Nachbearbeitung an. Der Schlussblock (Stimme A) zählt zum Budget und bleibt nur mit
    /// <paramref name="hasSuggestions"/>; der Dialog endet immer mit <see cref="ClosingSentence"/>.
    /// </summary>
    public static ScriptDraft Process(ScriptDraft draft, SpeechStyle style, int maxChars, bool hasSuggestions)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var maxTags = MaxTags(style);
        var dialogue = draft.Dialogue
            .Select(t => t with { Text = CleanTags(t.Text, maxTags) })
            .Where(t => t.Text.Length > 0)
            .ToList();
        var closing = hasSuggestions
            ? draft.Closing.Select(StripTags).Where(t => t.Length > 0).ToList()
            : [];

        var unique = RemoveRepeats(dialogue, closing);
        dialogue = [.. unique.Dialogue];
        closing = [.. unique.Closing];

        // Ein vom Modell selbst geschriebener Schlusssatz wird durch den festen ersetzt.
        while (dialogue.Count > 0 && IsClosingSentence(dialogue[^1]))
        {
            dialogue.RemoveAt(dialogue.Count - 1);
        }

        var budget = Math.Max(0, maxChars - closing.Sum(c => c.Length));
        var withClosing = new List<DialogueTurn>(StripGreeting(dialogue)) { ClosingSentence };
        var trimmed = Trim(withClosing, budget, ClosingSentence);

        var hook = StripTags(draft.Hook);
        if (hook.Length == 0 && trimmed.Count > 0)
        {
            hook = StripTags(trimmed[0].Text);
        }

        return new ScriptDraft(StripTags(draft.Title), hook, trimmed, closing);
    }

    private static bool IsClosingSentence(DialogueTurn turn) =>
        StripTags(turn.Text).TrimEnd('.', '!').Equals(ClosingSentence.Text.TrimEnd('.'), StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string text)
    {
        var letters = StripTags(text).ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray();
        return SpacePattern().Replace(new string(letters), " ").Trim();
    }

    [GeneratedRegex(@"\[([^\]]*)\]")]
    private static partial Regex TagPattern();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex SpacePattern();
}
