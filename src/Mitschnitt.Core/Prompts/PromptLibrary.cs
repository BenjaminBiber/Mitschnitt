using System.Collections.Concurrent;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Mitschnitt.Core.Prompts;

/// <summary>
/// Lädt Prompts (<c>Prompts/*.md</c>) und Schemas (<c>Prompts/Schemas/*.json</c>) als Embedded Resources.
/// Jede Ressource trägt eine Versionsnummer, die im Checkpoint gespeichert wird
/// (contracts/claude-aufruf.md › Prompt-Regeln). Prompts beginnen mit <c>---\nversion: N\n---</c>,
/// Schemas tragen <c>"$comment": "version N"</c>.
/// </summary>
public sealed partial class PromptLibrary
{
    /// <summary>Name des Prompts mit den gemeinsamen Regeln aller Schritte.</summary>
    public const string CommonRulesName = "common-rules";

    /// <summary>Name des Prompts mit den Stilregeln (research.md › R14).</summary>
    public const string StyleRulesName = "style-rules";

    private const string ResourcePrefix = "Mitschnitt.Core.Prompts.";
    private const string SchemaPrefix = ResourcePrefix + "Schemas.";

    private readonly Assembly _assembly;
    private readonly ConcurrentDictionary<string, PromptTemplate> _prompts = new();
    private readonly ConcurrentDictionary<string, SchemaResource> _schemas = new();

    /// <summary>Lädt aus der Assembly von Mitschnitt.Core.</summary>
    public PromptLibrary() : this(typeof(PromptLibrary).Assembly)
    {
    }

    /// <summary>Lädt aus einer anderen Assembly (Tests); Ressourcennamen beginnen mit <c>Mitschnitt.Core.Prompts.</c>.</summary>
    public PromptLibrary(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        _assembly = assembly;
    }

    /// <summary>Prompt nach Dateiname ohne Endung, z. B. <c>prefilter</c>.</summary>
    public PromptTemplate GetPrompt(string name)
    {
        return _prompts.GetOrAdd(name, static (n, self) => self.LoadPrompt(n), this);
    }

    /// <summary>Schema nach Dateiname ohne <c>.json</c>, z. B. <c>probe.schema</c> → Name <c>probe</c>.</summary>
    public SchemaResource GetSchema(string name)
    {
        return _schemas.GetOrAdd(name, static (n, self) => self.LoadSchema(n), this);
    }

    /// <summary>Ersetzt <c>{{platzhalter}}</c> in einem Prompt in einem Durchgang; Werte werden nicht erneut ausgewertet.</summary>
    public string Render(string name, IReadOnlyDictionary<string, string> values)
    {
        return Fill(GetPrompt(name).Body, values, name);
    }

    /// <summary>Gemeinsame Regeln aller Schritte; mit <paramref name="includeStyle"/> zusätzlich die Stilregeln (R14).</summary>
    public string SystemRules(bool includeStyle)
    {
        var common = GetPrompt(CommonRulesName).Body;
        return includeStyle ? common + "\n\n" + GetPrompt(StyleRulesName).Body : common;
    }

    /// <summary>Versionen der gemeinsamen Regeln und der Stilregeln für den Checkpoint.</summary>
    public string RulesVersion(bool includeStyle)
    {
        var version = $"{CommonRulesName}@{GetPrompt(CommonRulesName).Version}";
        return includeStyle ? $"{version}+{StyleRulesName}@{GetPrompt(StyleRulesName).Version}" : version;
    }

    /// <summary>Platzhalter-Ersetzung für beliebigen Text; <paramref name="name"/> dient nur der Fehlermeldung.</summary>
    public static string Fill(string body, IReadOnlyDictionary<string, string> values, string name)
    {
        ArgumentNullException.ThrowIfNull(values);
        return PlaceholderPattern().Replace(body, match =>
        {
            var key = match.Groups[1].Value;
            return values.TryGetValue(key, out var value)
                ? value
                : throw new InvalidOperationException($"Prompt „{name}“: Wert für Platzhalter „{key}“ fehlt.");
        });
    }

    private PromptTemplate LoadPrompt(string name)
    {
        var raw = ReadResource(ResourcePrefix + name + ".md", $"Prompt „{name}“");
        var match = FrontMatterPattern().Match(raw);
        if (!match.Success)
        {
            throw new InvalidOperationException($"Prompt „{name}“ hat keine Kopfzeile „version: N“.");
        }

        var body = raw[match.Length..].Trim('\r', '\n');
        return new PromptTemplate(name, int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), body);
    }

    private SchemaResource LoadSchema(string name)
    {
        var json = ReadResource(SchemaPrefix + name + ".schema.json", $"Schema „{name}“");
        var match = SchemaVersionPattern().Match(json);
        if (!match.Success)
        {
            throw new InvalidOperationException($"Schema „{name}“ hat keinen Eintrag „$comment“: „version N“.");
        }

        return new SchemaResource(name, int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), json);
    }

    private string ReadResource(string resourceName, string description)
    {
        using var stream = _assembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException($"{description} nicht gefunden (Ressource {resourceName}).");
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
        return reader.ReadToEnd();
    }

    [GeneratedRegex(@"\{\{\s*([A-Za-z][A-Za-z0-9_]*)\s*\}\}")]
    private static partial Regex PlaceholderPattern();

    [GeneratedRegex(@"\A---\r?\nversion:\s*(\d+)\s*\r?\n---[ \t]*(\r?\n|\z)")]
    private static partial Regex FrontMatterPattern();

    [GeneratedRegex("\"\\$comment\"\\s*:\\s*\"version\\s+(\\d+)\"")]
    private static partial Regex SchemaVersionPattern();
}
