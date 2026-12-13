using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Mitschnitt.Core.Abstractions;

/// <summary>
/// Schlüssel als JSON-Objekt <c>{dienst: wert}</c>, als Ganzes verschlüsselt in einer Datei.
/// Protokolliert nur Dienstnamen, nie Werte. Unlesbare Dateien gelten als leer.
/// </summary>
public class ProtectedFileSecretStore : ISecretStore
{
    private readonly string _path;
    private readonly ISecretProtector _protector;
    private readonly ILogger _logger;
    private readonly Lock _lock = new();

    /// <summary>Speicher in <paramref name="path"/> mit <paramref name="protector"/>.</summary>
    public ProtectedFileSecretStore(string path, ISecretProtector protector, ILogger? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
        _protector = protector;
        _logger = logger ?? NullLogger.Instance;
    }

    /// <inheritdoc />
    public string? Get(string service)
    {
        var key = Normalize(service);
        lock (_lock)
        {
            return Load().GetValueOrDefault(key);
        }
    }

    /// <inheritdoc />
    public bool Has(string service) => Get(service) is not null;

    /// <inheritdoc />
    public void Set(string service, string value)
    {
        var key = Normalize(service);
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        lock (_lock)
        {
            var secrets = Load();
            secrets[key] = value.Trim();
            Save(secrets);
        }

        _logger.LogInformation("Schlüssel für {Service} hinterlegt.", key);
    }

    /// <inheritdoc />
    public void Clear(string service)
    {
        var key = Normalize(service);
        lock (_lock)
        {
            var secrets = Load();
            if (!secrets.Remove(key))
            {
                return;
            }

            Save(secrets);
        }

        _logger.LogInformation("Schlüssel für {Service} entfernt.", key);
    }

    private static string Normalize(string service)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(service);
        return service.Trim().ToLowerInvariant();
    }

    private Dictionary<string, string> Load()
    {
        if (!File.Exists(_path))
        {
            return [];
        }

        try
        {
            var plain = _protector.Unprotect(File.ReadAllBytes(_path));
            return JsonSerializer.Deserialize<Dictionary<string, string>>(plain) ?? [];
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException)
        {
            // Keine Ausnahme-Details: sie könnten Teile des Inhalts enthalten.
            _logger.LogWarning("Schlüsseldatei ist nicht lesbar ({Error}), sie gilt als leer.", ex.GetType().Name);
            return [];
        }
    }

    private void Save(Dictionary<string, string> secrets)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var data = _protector.Protect(JsonSerializer.SerializeToUtf8Bytes(secrets));
        var temp = _path + ".tmp";
        File.WriteAllBytes(temp, data);
        File.Move(temp, _path, overwrite: true);
    }
}
