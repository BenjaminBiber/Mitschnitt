using System.Text.RegularExpressions;

namespace Mitschnitt.Core.Tests.Security;

/// <summary>
/// Sichert quickstart.md V18 im Quelltext ab: Programme startet die App nur an bekannten Stellen
/// (<c>claude</c>, Explorer, Browser für Weblinks), und sie öffnet keinen lauschenden Port – außer dem lokalen Server
/// der Avalonia-Hülle, der nur an <c>127.0.0.1</c> bindet (docs/plan-mac-windows.md › 3.2).
/// </summary>
public class ShieldingSourceTests
{
    private static readonly Regex ProcessStart = new(@"\bProcess\.Start\s*\(|\bnew\s+ProcessStartInfo\b");

    private static readonly Regex Listener = new(
        @"\b(HttpListener|TcpListener|UdpClient|WebApplication|UseKestrel|UseUrls)\b|\.Listen\s*\(|\.Bind\s*\(|--remote-debugging");

    private static readonly string[] AllowedProcessStarts =
    [
        "src/Mitschnitt.Core/Claude/SystemClaudeProcessStarter.cs",
        "src/Mitschnitt.App/Web/WebViewHost.cs",
        "src/Mitschnitt.Platform/MacOS/SystemProcessRunner.cs",
        "src/Mitschnitt.Platform/Windows/ExplorerFileRevealer.cs",
    ];

    [Fact]
    public void Programme_werden_nur_an_bekannten_Stellen_gestartet()
    {
        var found = SourceFilesMatching(ProcessStart);

        Assert.Equal(AllowedProcessStarts.Order(StringComparer.Ordinal), found);
    }

    private static readonly string[] AllowedListeners =
    [
        "src/Mitschnitt.Content/LocalContentServer.cs",
    ];

    [Fact]
    public void Lauschender_Port_nur_im_lokalen_Server()
    {
        Assert.Equal(AllowedListeners, SourceFilesMatching(Listener));
    }

    [Fact]
    public void Lokaler_Server_bindet_nur_an_IPv4_Loopback()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Mitschnitt.Content", "LocalContentServer.cs"));

        Assert.Contains("Listen(IPAddress.Loopback, 0)", source, StringComparison.Ordinal);
        Assert.DoesNotContain("ListenLocalhost", source, StringComparison.Ordinal);
        Assert.DoesNotContain("ListenAnyIP", source, StringComparison.Ordinal);
        Assert.DoesNotContain("UseUrls", source, StringComparison.Ordinal);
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
