namespace Mitschnitt.Core.Overview;

/// <summary>Fundstelle einer Meldung im Überblick.</summary>
/// <param name="Label">Name der Quelle, sonst der Host der Adresse.</param>
/// <param name="Url">Adresse.</param>
public sealed record OverviewSource(string Label, string Url);
