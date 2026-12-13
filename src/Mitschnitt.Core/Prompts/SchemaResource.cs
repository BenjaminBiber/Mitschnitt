namespace Mitschnitt.Core.Prompts;

/// <summary>Ein JSON-Schema aus <c>Prompts/Schemas/*.json</c> mit seiner Versionsnummer.</summary>
public sealed record SchemaResource(string Name, int Version, string Json);
