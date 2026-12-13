namespace Mitschnitt.Core.Prompts;

/// <summary>Ein Prompt aus <c>Prompts/*.md</c> mit seiner Versionsnummer (ohne Kopfzeilen).</summary>
public sealed record PromptTemplate(string Name, int Version, string Body);
