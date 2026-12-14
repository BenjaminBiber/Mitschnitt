using System.Text.RegularExpressions;

namespace Mitschnitt.Core.Claude;

/// <summary>Baut und prüft die Argumente für den <c>claude</c>-Prozess (contracts/claude-aufruf.md).</summary>
public static partial class ClaudeArguments
{
    /// <summary>Argumente, die jeder Aufruf trägt.</summary>
    public static IReadOnlyList<string> Fixed { get; } =
    [
        "-p", "--safe-mode", "--restricted", "--strict-mcp-config", "--no-session-persistence",
        "--permission-mode", "dontAsk", "--permission-prompts", "none", "--output-format", "json",
    ];

    private static readonly string[] _forbiddenArguments =
    [
        "--dangerously-skip-permissions", "--allow-dangerously-skip-permissions", "--add-dir",
        "--mcp-config", "--plugin-dir", "--settings",
    ];

    private static readonly string[] _forbiddenTools = ["Bash", "PowerShell", "Write", "Edit", "NotebookEdit"];

    private static readonly string[] _allowedEfforts = ["low", "medium", "high"];

    /// <summary>Werkzeugliste für <c>--tools</c>.</summary>
    public static string ToolList(ClaudeTools tools) => tools switch
    {
        ClaudeTools.None => "",
        ClaudeTools.Web => "WebSearch,WebFetch",
        ClaudeTools.ReadOnlyFiles => "Read,Glob,Grep",
        _ => throw new ArgumentOutOfRangeException(nameof(tools), tools, null),
    };

    /// <summary>
    /// Baut die vollständige, geprüfte Argumentliste. Gesperrte Domains werden bei Web-Werkzeugen zu Verbotsregeln
    /// <c>--disallowedTools "WebFetch(domain:d),WebFetch(domain:*.d)"</c> (Sperrliste, contracts/claude-aufruf.md).
    /// </summary>
    public static IReadOnlyList<string> Build(
        string model, ClaudeTools tools, string jsonSchema, string? systemPrompt = null, string? effort = null,
        IReadOnlyList<string>? deniedDomains = null)
    {
        if (string.IsNullOrWhiteSpace(model))
        {
            throw new ArgumentException("Modell fehlt.", nameof(model));
        }

        if (string.IsNullOrWhiteSpace(jsonSchema))
        {
            throw new ArgumentException("JSON-Schema fehlt.", nameof(jsonSchema));
        }

        if (effort is not null && !_allowedEfforts.Contains(effort))
        {
            throw new ArgumentException($"Unbekannter Effort '{effort}'.", nameof(effort));
        }

        var toolList = ToolList(tools);
        var args = new List<string>(Fixed) { "--model", model, "--tools", toolList };
        if (toolList.Length > 0)
        {
            args.Add("--allowedTools");
            args.Add(toolList);
        }

        if (tools == ClaudeTools.Web && DenyRules(deniedDomains) is { Length: > 0 } rules)
        {
            args.Add("--disallowedTools");
            args.Add(rules);
        }

        args.Add("--json-schema");
        args.Add(jsonSchema);
        if (!string.IsNullOrEmpty(systemPrompt))
        {
            args.Add("--append-system-prompt");
            args.Add(systemPrompt);
        }

        if (effort is not null)
        {
            args.Add("--effort");
            args.Add(effort);
        }

        Validate(args);
        return args;
    }

    /// <summary>Verbotsregeln für <c>WebFetch</c> je Domain und ihre Unterdomains; nur gültige Domainnamen.</summary>
    public static string DenyRules(IReadOnlyList<string>? domains) => string.Join(',',
        (domains ?? [])
            .Select(d => d.Trim().ToLowerInvariant())
            .Where(d => DomainPattern().IsMatch(d))
            .Distinct(StringComparer.Ordinal)
            .SelectMany(d => new[] { $"WebFetch(domain:{d})", $"WebFetch(domain:*.{d})" }));

    /// <summary>Wirft, wenn ein verbotenes Argument oder Werkzeug enthalten ist.</summary>
    public static void Validate(IReadOnlyList<string> args)
    {
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            var name = arg.Split('=', 2)[0];
            if (_forbiddenArguments.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Verbotenes claude-Argument: {name}");
            }

            if (name is "--tools" or "--allowedTools" or "--allowed-tools")
            {
                var value = arg.Contains('=') ? arg.Split('=', 2)[1] : i + 1 < args.Count ? args[i + 1] : "";
                var forbidden = value
                    .Split([',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(t => t.Split('(', 2)[0])
                    .FirstOrDefault(t => _forbiddenTools.Contains(t, StringComparer.OrdinalIgnoreCase));
                if (forbidden is not null)
                {
                    throw new InvalidOperationException($"Verbotenes claude-Werkzeug: {forbidden}");
                }
            }
        }
    }

    [GeneratedRegex(@"^(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z0-9-]{2,63}$")]
    private static partial Regex DomainPattern();
}
