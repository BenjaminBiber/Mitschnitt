using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Abstractions;

namespace Mitschnitt.Platform.MacOS;

/// <summary>
/// Schlüssel im Anmelde-Schlüsselbund: ein Eintrag (Dienst <see cref="Service"/>) mit allen Schlüsseln als JSON,
/// Base64-kodiert, weil <c>security … -w</c> Werte mit Umlauten sonst als Hex-Kette liefert (plan-mac-windows.md ›
/// 12.3 Nr. 3). Geschrieben wird über <c>security -i</c> mit dem Wert auf der Standardeingabe, damit er nie in einer
/// Prozessliste steht. Protokolliert nur Dienstnamen, nie Werte.
/// </summary>
public sealed partial class KeychainSecretStore : ISecretStore
{
    /// <summary>Dienstname des Eintrags.</summary>
    public const string Service = "de.benjaminbiber.mitschnitt";

    /// <summary>Konto des Eintrags für den Standard-Datenordner.</summary>
    public const string DefaultAccount = "secrets";

    private const string Security = "/usr/bin/security";
    private const int ItemNotFound = 44;
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(15);

    private readonly IProcessRunner _runner;
    private readonly string _account;
    private readonly ILogger _logger;
    private readonly Lock _lock = new();
    private Dictionary<string, string>? _cache;

    public KeychainSecretStore(IProcessRunner runner, string account, ILogger<KeychainSecretStore> logger)
    {
        ArgumentNullException.ThrowIfNull(runner);
        if (!SafeToken().IsMatch(account))
        {
            throw new ArgumentException("Kontoname nur aus Buchstaben, Ziffern, Punkt und Bindestrich.", nameof(account));
        }

        _runner = runner;
        _account = account;
        _logger = logger;
    }

    /// <summary>Konto je Datenordner: der Standardordner teilt sich keinen Eintrag mit einem Entwicklungsordner.</summary>
    public static string AccountFor(string dataRoot, bool isDefaultRoot)
    {
        if (isDefaultRoot)
        {
            return DefaultAccount;
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(dataRoot)));
        return DefaultAccount + "-" + Convert.ToHexStringLower(hash, 0, 6);
    }

    /// <summary>Zeile für <c>security -i</c>, die den Eintrag anlegt oder ersetzt.</summary>
    public static string AddCommand(string account, string base64) =>
        $"add-generic-password -U -a \"{account}\" -s \"{Service}\" -l \"Mitschnitt\" -w \"{base64}\"\n";

    /// <summary>Schlüssel als Base64-kodiertes JSON (nur ASCII).</summary>
    public static string Encode(IReadOnlyDictionary<string, string> secrets) =>
        Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(secrets));

    /// <summary>Liest das Base64-kodierte JSON; <c>null</c>, wenn es keins ist.</summary>
    public static Dictionary<string, string>? Decode(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(Convert.FromBase64String(text.Trim()));
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public string? Get(string service)
    {
        var key = Normalize(service);
        lock (_lock)
        {
            try
            {
                return Load().GetValueOrDefault(key);
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning("Schlüsselbund nicht lesbar: {Message}", ex.Message);
                return null;
            }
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
            var secrets = new Dictionary<string, string>(Load()) { [key] = value.Trim() };
            Save(secrets);
        }

        _logger.LogInformation("Schlüssel für {Service} im Schlüsselbund hinterlegt.", key);
    }

    /// <inheritdoc />
    public void Clear(string service)
    {
        var key = Normalize(service);
        lock (_lock)
        {
            var secrets = new Dictionary<string, string>(Load());
            if (!secrets.Remove(key))
            {
                return;
            }

            Save(secrets);
        }

        _logger.LogInformation("Schlüssel für {Service} aus dem Schlüsselbund entfernt.", key);
    }

    private static string Normalize(string service)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(service);
        return service.Trim().ToLowerInvariant();
    }

    /// <summary>Alle Schlüssel; nach dem ersten Lesen aus dem Speicher, denn nur diese Instanz schreibt den Eintrag.</summary>
    /// <exception cref="InvalidOperationException">Der Schlüsselbund ließ sich nicht lesen (z. B. gesperrt).</exception>
    private Dictionary<string, string> Load()
    {
        if (_cache is not null)
        {
            return _cache;
        }

        var run = _runner.Run(Security, ["find-generic-password", "-a", _account, "-s", Service, "-w"], null, _timeout);
        if (run.ExitCode == ItemNotFound)
        {
            return _cache = [];
        }

        if (!run.Succeeded)
        {
            throw new InvalidOperationException($"security endete mit {run.ExitCode}.");
        }

        _cache = Decode(run.StdOut) ?? throw new InvalidOperationException("Der Eintrag im Schlüsselbund ist beschädigt.");
        return _cache;
    }

    /// <exception cref="InvalidOperationException">Der Schlüsselbund ließ sich nicht schreiben.</exception>
    private void Save(Dictionary<string, string> secrets)
    {
        ProcessRun run;
        if (secrets.Count == 0)
        {
            run = _runner.Run(Security, ["delete-generic-password", "-a", _account, "-s", Service], null, _timeout);
            if (run.ExitCode == ItemNotFound)
            {
                run = run with { ExitCode = 0 };
            }
        }
        else
        {
            run = _runner.Run(Security, ["-i"], AddCommand(_account, Encode(secrets)), _timeout);
        }

        _cache = null;
        if (!run.Succeeded)
        {
            throw new InvalidOperationException($"Der Schlüsselbund ließ sich nicht schreiben (security endete mit {run.ExitCode}).");
        }

        _cache = secrets;
    }

    [GeneratedRegex("^[A-Za-z0-9.-]+$")]
    private static partial Regex SafeToken();
}
