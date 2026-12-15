namespace Mitschnitt.Core.Channels;

/// <summary>Was einen Kanal speist.</summary>
public sealed record ChannelCoverage(long Id, string Name, bool Active, bool Unsupplied, IReadOnlyList<CoverageRow> Rows);
