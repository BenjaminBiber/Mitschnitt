namespace Mitschnitt.Core.Sources;

/// <summary>Eine zu übernehmende Quelle aus <c>sources.addMany</c>; Typ als Spaltentext, Showcase null = Voreinstellung, Kanäle leer = für alle.</summary>
public sealed record SourceCandidate(string? Type, string? Value, string? Label = null, bool? IsShowcaseSource = null,
    IReadOnlyList<long>? ChannelIds = null);
