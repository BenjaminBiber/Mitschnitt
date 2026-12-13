namespace Mitschnitt.Core.Claude;

/// <summary>Bereinigt die Umgebung des <c>claude</c>-Prozesses, damit immer das Abo genutzt wird (FR-022).</summary>
public static class ClaudeEnvironment
{
    /// <summary>Variablen, die nie an den Kindprozess gehen.</summary>
    public static IReadOnlyList<string> RemovedVariables { get; } =
    [
        "ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN", "ANTHROPIC_BASE_URL",
        "CLAUDE_CODE_USE_BEDROCK", "CLAUDE_CODE_USE_VERTEX", "CLAUDE_CODE_USE_FOUNDRY", "AWS_BEARER_TOKEN_BEDROCK",
    ];

    /// <summary>
    /// Präfixe, deren Variablen ebenfalls nie an den Kindprozess gehen: Schlüssel, Endpunkte, Kopfzeilen und
    /// Modellvorgaben (<c>ANTHROPIC_*</c>) sowie Schalter für andere Anbieter (<c>CLAUDE_CODE_USE_*</c>).
    /// </summary>
    public static IReadOnlyList<string> RemovedPrefixes { get; } = ["ANTHROPIC_", "CLAUDE_CODE_USE_"];

    /// <summary>Name der Variablen für den Profilordner.</summary>
    public const string ConfigDirVariable = "CLAUDE_CONFIG_DIR";

    /// <summary>
    /// Hängt <paramref name="directories"/> hinten an <c>PATH</c> an, soweit sie dort noch fehlen; so findet
    /// <c>claude</c> auch beim Start aus dem Finder oder einem LaunchAgent seine Laufzeit (z. B. <c>node</c>).
    /// </summary>
    public static void AppendPath(IDictionary<string, string?> environment, IEnumerable<string> directories, char separator)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(directories);
        var key = environment.Keys.FirstOrDefault(name => name.Equals("PATH", StringComparison.OrdinalIgnoreCase)) ?? "PATH";
        var current = environment.TryGetValue(key, out var value) ? value ?? string.Empty : string.Empty;
        var parts = current.Split(separator, StringSplitOptions.RemoveEmptyEntries).ToList();
        foreach (var directory in directories)
        {
            if (!string.IsNullOrWhiteSpace(directory) && !parts.Contains(directory, StringComparer.Ordinal))
            {
                parts.Add(directory);
            }
        }

        environment[key] = string.Join(separator, parts);
    }

    /// <summary>Entfernt Schlüssel-Variablen und setzt bzw. entfernt <c>CLAUDE_CONFIG_DIR</c> je nach Profil.</summary>
    public static void Apply(IDictionary<string, string?> environment, ClaudeProfile profile)
    {
        foreach (var key in environment.Keys.ToList())
        {
            if (key.Equals(ConfigDirVariable, StringComparison.OrdinalIgnoreCase)
                || RemovedVariables.Contains(key, StringComparer.OrdinalIgnoreCase)
                || RemovedPrefixes.Any(prefix => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            {
                environment.Remove(key);
            }
        }

        if (profile.ConfigDirectory is not null)
        {
            environment[ConfigDirVariable] = profile.ConfigDirectory;
        }
    }
}
