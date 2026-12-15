namespace Mitschnitt.Core.Channels;

/// <summary>Antwort von <c>sources.coverage</c>: Zeitraum in Tagen und je Kanal seine Quellen.</summary>
public sealed record CoverageView(int Days, IReadOnlyList<ChannelCoverage> Channels);
