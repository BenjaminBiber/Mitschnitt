using System.Reflection;

namespace Mitschnitt.Host;

/// <summary>Version der App aus <c>Directory.Build.props</c>.</summary>
public static class AppVersion
{
    /// <summary>Informationsversion ohne Build-Metadaten (z. B. <c>0.1.0</c>).</summary>
    public static string Current { get; } = Read();

    private static string Read()
    {
        var assembly = typeof(AppVersion).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString()
            ?? "0.0.0";
        var metadata = version.IndexOf('+');
        return metadata >= 0 ? version[..metadata] : version;
    }
}
