using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Mitschnitt.Core.Projects;

/// <summary>
/// Kopiert einen Projektordner als gefilterten Lese-Schnappschuss in einen Arbeitsordner (research.md › R4):
/// Verzeichnisbaum als Text, Dokumente, Projektdateien und eine begrenzte Zahl Quelldateien; ohne Build-Ordner,
/// Binärdateien und Geheimnisse.
/// </summary>
public sealed class ProjectSnapshotBuilder
{
    /// <summary>Name der Baumdatei im Arbeitsordner.</summary>
    public const string TreeFileName = "_verzeichnisbaum.txt";

    private static readonly HashSet<string> ExcludedDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", "node_modules", "bin", "obj", "dist", "build", ".venv", "graphify-out", "TestResults",
    };

    private static readonly Regex[] SecretPatterns = new[]
    {
        ".env*", "*.pem", "*.pfx", "*.key", "*.p12", "id_rsa*", "*secret*", "*credential*",
        "settings.local.json", ".npmrc", ".netrc",
    }.Select(GlobToRegex).ToArray();

    private static readonly Regex AppSettingsVariant = new(@"^appsettings\..+\.json$", RegexOptions.IgnoreCase);

    private static readonly Regex[] ProjectFilePatterns = new[]
    {
        "*.csproj", "*.slnx", "Directory.*.props", "package.json", "Cargo.toml", "pyproject.toml", "go.mod",
    }.Select(GlobToRegex).ToArray();

    private static readonly HashSet<string> SourceExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".razor", ".cshtml", ".fs", ".ts", ".tsx", ".js", ".jsx", ".mjs", ".cjs", ".vue", ".svelte",
        ".py", ".go", ".rs", ".java", ".kt", ".swift", ".c", ".h", ".cpp", ".hpp", ".rb", ".php", ".sql",
        ".ps1", ".sh", ".css", ".scss", ".html",
    };

    private readonly int _maxSourceFiles;
    private readonly long _maxSourceFileBytes;
    private readonly long _maxTotalBytes;

    /// <summary>Legt die Grenzen fest; Standard nach R4: 40 Quelldateien, je 20 KB, insgesamt 1,5 MB.</summary>
    public ProjectSnapshotBuilder(int maxSourceFiles = 40, long maxSourceFileBytes = 20 * 1024, long maxTotalBytes = 1536 * 1024)
    {
        _maxSourceFiles = maxSourceFiles;
        _maxSourceFileBytes = maxSourceFileBytes;
        _maxTotalBytes = maxTotalBytes;
    }

    /// <summary>Baut den Schnappschuss von <paramref name="projectDirectory"/> in <paramref name="targetDirectory"/>.</summary>
    public ProjectSnapshot Build(string projectDirectory, string targetDirectory)
    {
        var root = Path.GetFullPath(projectDirectory);
        if (!Directory.Exists(root))
        {
            throw new DirectoryNotFoundException($"Projektordner nicht gefunden: {root}");
        }

        var visible = new List<string>();
        var treeLines = new List<string>();
        CollectVisible(root, root, visible, treeLines);

        var documents = visible.Where(IsDocumentOrProjectFile).ToList();
        var sources = visible
            .Where(p => !IsDocumentOrProjectFile(p) && SourceExtensions.Contains(Path.GetExtension(p)))
            .GroupBy(p => Path.GetDirectoryName(p) ?? string.Empty)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .SelectMany(g => g.OrderBy(p => p, StringComparer.Ordinal))
            .ToList();

        Directory.CreateDirectory(targetDirectory);
        var copied = new List<string>();
        long total = 0;

        foreach (var relative in documents)
        {
            TryCopy(root, targetDirectory, relative, long.MaxValue, copied, ref total);
        }

        var sourceCount = 0;
        foreach (var relative in sources)
        {
            if (sourceCount >= _maxSourceFiles)
            {
                break;
            }

            if (TryCopy(root, targetDirectory, relative, _maxSourceFileBytes, copied, ref total))
            {
                sourceCount++;
            }
        }

        var tree = string.Join('\n', treeLines) + "\n";
        File.WriteAllText(Path.Combine(targetDirectory, TreeFileName), tree, new UTF8Encoding(false));

        copied.Sort(StringComparer.Ordinal);
        return new ProjectSnapshot(targetDirectory, copied, total, ComputeHash(tree, targetDirectory, copied));
    }

    private bool TryCopy(string root, string target, string relative, long maxFileBytes, List<string> copied, ref long total)
    {
        var source = Path.Combine(root, relative);
        var length = new FileInfo(source).Length;
        if (length > maxFileBytes || total + length > _maxTotalBytes || IsBinary(source))
        {
            return false;
        }

        var destination = Path.Combine(target, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(source, destination, overwrite: true);
        total += length;
        copied.Add(relative.Replace('\\', '/'));
        return true;
    }

    private static void CollectVisible(string root, string directory, List<string> files, List<string> treeLines)
    {
        foreach (var sub in Directory.EnumerateDirectories(directory).OrderBy(d => d, StringComparer.Ordinal))
        {
            var info = new DirectoryInfo(sub);
            if (ExcludedDirectories.Contains(info.Name) || info.LinkTarget is not null)
            {
                continue;
            }

            treeLines.Add(Path.GetRelativePath(root, sub).Replace('\\', '/') + "/");
            CollectVisible(root, sub, files, treeLines);
        }

        foreach (var file in Directory.EnumerateFiles(directory).OrderBy(f => f, StringComparer.Ordinal))
        {
            var info = new FileInfo(file);
            if (IsSecret(info.Name) || info.LinkTarget is not null)
            {
                continue;
            }

            var relative = Path.GetRelativePath(root, file);
            treeLines.Add(relative.Replace('\\', '/'));
            files.Add(relative);
        }
    }

    /// <summary>Gilt der Dateiname als Geheimnis und wird nie übernommen?</summary>
    public static bool IsSecret(string fileName) =>
        SecretPatterns.Any(r => r.IsMatch(fileName))
        || (AppSettingsVariant.IsMatch(fileName) && !fileName.Equals("appsettings.json", StringComparison.OrdinalIgnoreCase));

    private static bool IsDocumentOrProjectFile(string relative)
    {
        var parts = relative.Replace('\\', '/').Split('/');
        var name = parts[^1];
        if (parts.Length == 1 && (name.StartsWith("README", StringComparison.OrdinalIgnoreCase)
            || name.Equals("CLAUDE.md", StringComparison.OrdinalIgnoreCase)
            || name.Equals("AGENTS.md", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        if (parts[0].Equals("docs", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (parts[0].Equals("specs", StringComparison.OrdinalIgnoreCase)
            && (name.Equals("spec.md", StringComparison.OrdinalIgnoreCase) || name.Equals("plan.md", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return ProjectFilePatterns.Any(r => r.IsMatch(name));
    }

    private static bool IsBinary(string path)
    {
        var buffer = new byte[8192];
        using var stream = File.OpenRead(path);
        var read = stream.Read(buffer, 0, buffer.Length);
        return Array.IndexOf(buffer, (byte)0, 0, read) >= 0;
    }

    private static string ComputeHash(string tree, string target, IReadOnlyList<string> files)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes(tree));
        foreach (var relative in files)
        {
            hash.AppendData(Encoding.UTF8.GetBytes("\0" + relative + "\0"));
            hash.AppendData(File.ReadAllBytes(Path.Combine(target, relative)));
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private static Regex GlobToRegex(string glob) =>
        new("^" + Regex.Escape(glob).Replace(@"\*", ".*") + "$", RegexOptions.IgnoreCase);
}
