using Mitschnitt.Core.Abstractions;

namespace Mitschnitt.Core.Tests.Sources;

/// <summary>Schlüsselspeicher im Arbeitsspeicher.</summary>
public sealed class MemorySecretStore : ISecretStore
{
    private readonly Dictionary<string, string> _values = [];

    public string? Get(string service) => _values.GetValueOrDefault(service);

    public bool Has(string service) => _values.ContainsKey(service);

    public void Set(string service, string value) => _values[service] = value;

    public void Clear(string service) => _values.Remove(service);
}
