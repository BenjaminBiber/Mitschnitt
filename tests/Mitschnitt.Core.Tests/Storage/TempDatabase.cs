using Mitschnitt.Core.Storage;

namespace Mitschnitt.Core.Tests.Storage;

/// <summary>Initialisierte Datenbank in einem temporären Ordner, der beim Aufräumen gelöscht wird.</summary>
public abstract class TempDatabase : IDisposable
{
    private readonly string _directory;

    protected TempDatabase()
    {
        _directory = Path.Combine(Path.GetTempPath(), "mitschnitt-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        Database = new Database(Path.Combine(_directory, "mitschnitt.db"));
        Database.Initialize();
    }

    protected Database Database { get; }

    protected static DateTimeOffset T0 { get; } = new(2026, 3, 1, 8, 30, 0, TimeSpan.Zero);

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
        GC.SuppressFinalize(this);
    }
}
