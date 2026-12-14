namespace Mitschnitt.Core.Interests;

/// <summary>Zugang zu den Inhalten einer vorgeschlagenen Quelle.</summary>
public enum SourceAccess
{
    /// <summary>Frei lesbar.</summary>
    Free,

    /// <summary>Teilweise hinter einer Bezahlschranke.</summary>
    Partial,

    /// <summary>Kostenpflichtig.</summary>
    Paid,
}
