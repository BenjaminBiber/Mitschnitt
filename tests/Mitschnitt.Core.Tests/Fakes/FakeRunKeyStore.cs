using Mitschnitt.Core.Abstractions;

namespace Mitschnitt.Core.Tests.Fakes;

/// <summary>Autostart-Einträge im Speicher.</summary>
public sealed class FakeRunKeyStore : IRunKeyStore
{
    public Dictionary<string, string> Entries { get; } = new(StringComparer.OrdinalIgnoreCase);

    public int Writes { get; private set; }

    public string? Get(string name) => Entries.GetValueOrDefault(name);

    public void Set(string name, string command)
    {
        Entries[name] = command;
        Writes++;
    }

    public void Delete(string name) => Entries.Remove(name);
}
