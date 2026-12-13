using System.Globalization;

namespace Mitschnitt.Core.Storage;

/// <summary>Ein Migrationsskript mit Version und Name aus dem Dateinamen <c>NNNN_name.sql</c>.</summary>
/// <param name="Version">Laufende Nummer, beginnend bei 1.</param>
/// <param name="Name">Name hinter der Nummer.</param>
/// <param name="Sql">Inhalt des Skripts.</param>
public sealed record Migration(int Version, string Name, string Sql)
{
    /// <summary>Liest Version und Name aus einem Dateinamen ohne Endung wie <c>0001_initial</c>.</summary>
    public static Migration Parse(string fileName, string sql)
    {
        var separator = fileName.IndexOf('_');
        if (separator <= 0
            || !int.TryParse(fileName[..separator], NumberStyles.None, CultureInfo.InvariantCulture, out var version)
            || version <= 0)
        {
            throw new FormatException($"Migrationsname „{fileName}“ entspricht nicht NNNN_name.");
        }

        return new Migration(version, fileName[(separator + 1)..], sql);
    }
}
