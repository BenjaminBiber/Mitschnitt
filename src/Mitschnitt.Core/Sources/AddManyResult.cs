namespace Mitschnitt.Core.Sources;

/// <summary>Ergebnis von <c>sources.addMany</c>: angelegte und übersprungene (schon vorhandene oder doppelte) Quellen.</summary>
public sealed record AddManyResult(int Added, int Skipped);
