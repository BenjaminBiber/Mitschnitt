using System.Text.RegularExpressions;

namespace Mitschnitt.Core.Tests.Security;

/// <summary>
/// Sichert quickstart.md V18 im Quelltext ab: Programme startet die App nur an bekannten Stellen
/// (<c>claude</c>, Explorer, Browser für Weblinks), und sie öffnet keinen lauschenden Port.
/// </summary>
public class ShieldingSourceTests
{
    private static readonly Regex ProcessStart = new(@"\bProcess\.Start\s*\(|\bnew\s+ProcessStartInfo\b");

    private static readonly Regex Listener = new(
        @"\b(HttpListener|TcpListener|UdpClient|WebApplication|UseKestrel|UseUrls)\b|\.Listen\s*\(|\.Bind\s*\(|--remote-debugging");

    private static readonly string[] AllowedProcessStarts =
    [
        "src/Mitschnitt.Core/Claude/SystemClaudeProcessStarter.cs",
        "src/Mitschnitt.App/Web/Handlers/EpisodesOpenFolderHandler.cs",
        "src/Mitschnitt.App/Web/WebViewHost.cs",
    ];

    [Fact]
    public void Programme_werden_nur_an_bekannten_Stellen_gestartet()
    {
        var found = SourceFilesMatching(ProcessStart);

        Assert.Equal(AllowedProcessStarts.Order(StringComparer.Ordinal), found);
    }

    [Fact]
    public void Kein_lauschender_Port_im_Quelltext()
    {
        Assert.Empty(SourceFilesMatching(Listener));
    }

    private static List<string> SourceFilesMatching(Regex pattern)
    {
        var root = RepositoryRoot();
        return Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => pattern.IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Mitschnitt.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Mitschnitt.slnx nicht gefunden.");
    }
}
