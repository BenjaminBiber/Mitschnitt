using System.Text.RegularExpressions;

namespace Mitschnitt.Core.Speech;

/// <summary>Regiehinweise im Dialogskript (Audio-Tags wie <c>[lacht]</c>); lokale Stimmen würden sie vorlesen.</summary>
public static partial class StageDirections
{
    /// <summary>Entfernt Regiehinweise in eckigen Klammern und glättet die Leerzeichen.</summary>
    public static string Strip(string text)
    {
        var withoutTags = TagPattern().Replace(text, " ");
        var collapsed = SpacePattern().Replace(withoutTags, " ");
        return SpaceBeforePunctuation().Replace(collapsed, "$1").Trim();
    }

    [GeneratedRegex(@"\[[^\[\]]*\]")]
    private static partial Regex TagPattern();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacePattern();

    [GeneratedRegex(@"\s+([.,!?;:])")]
    private static partial Regex SpaceBeforePunctuation();
}
