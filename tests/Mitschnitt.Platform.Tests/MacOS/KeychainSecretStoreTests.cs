using Microsoft.Extensions.Logging.Abstractions;
using Mitschnitt.Platform.MacOS;

namespace Mitschnitt.Platform.Tests.MacOS;

public sealed class KeychainSecretStoreTests
{
    private readonly FakeKeychain _keychain = new();
    private readonly FakeProcessRunner _runner = new();

    public KeychainSecretStoreTests() => _runner.Respond = _keychain.Handle;

    private KeychainSecretStore Store() => new(_runner, "secrets-test", NullLogger<KeychainSecretStore>.Instance);

    [Fact]
    public void Leerer_Schluesselbund_hat_keine_Schluessel()
    {
        Assert.Null(Store().Get("elevenlabs"));
        Assert.False(Store().Has("x"));
    }

    [Fact]
    public void Schluessel_uebersteht_eine_neue_Instanz()
    {
        Store().Set("ElevenLabs", "  sk_abc  ");

        Assert.Equal("sk_abc", Store().Get("elevenlabs"));
    }

    [Fact]
    public void Umlaute_werden_als_ASCII_abgelegt()
    {
        Store().Set("x", "Schlüssel-äöüß-€");

        Assert.Matches("^[A-Za-z0-9+/=]+$", _keychain.Stored);
        Assert.Equal("Schlüssel-äöüß-€", Store().Get("x"));
    }

    [Fact]
    public void Wert_steht_nur_auf_der_Standardeingabe()
    {
        Store().Set("x", "geheim");

        var write = _runner.Calls.Single(call => call.Arguments[0] == "-i");
        Assert.Equal(["-i"], write.Arguments);
        Assert.All(_runner.Calls, call => Assert.DoesNotContain(call.Arguments, argument => argument.Contains(_keychain.Stored!, StringComparison.Ordinal)));
        Assert.Contains("-s \"de.benjaminbiber.mitschnitt\"", write.Input, StringComparison.Ordinal);
        Assert.Contains("-a \"secrets-test\"", write.Input, StringComparison.Ordinal);
    }

    [Fact]
    public void Mehrere_Schluessel_in_einem_Eintrag_und_Loeschen_des_letzten_entfernt_ihn()
    {
        var store = Store();
        store.Set("a", "1");
        store.Set("b", "2");
        store.Clear("a");
        Assert.Equal("2", Store().Get("b"));
        Assert.Null(Store().Get("a"));

        store.Clear("b");

        Assert.Null(_keychain.Stored);
        Assert.Contains(_runner.Calls, call => call.Arguments[0] == "delete-generic-password");
    }

    [Fact]
    public void Gesperrter_Schluesselbund_gilt_beim_Lesen_als_leer_und_ueberschreibt_beim_Schreiben_nichts()
    {
        Store().Set("a", "1");
        _keychain.ReadExitCode = 51;

        Assert.Null(Store().Get("a"));
        Assert.Throws<InvalidOperationException>(() => Store().Set("b", "2"));
        _keychain.ReadExitCode = 0;
        Assert.Equal("1", Store().Get("a"));
    }

    [Fact]
    public void Konto_je_Datenordner()
    {
        Assert.Equal("secrets", KeychainSecretStore.AccountFor("/Users/x/Library/Application Support/Mitschnitt", isDefaultRoot: true));
        var custom = KeychainSecretStore.AccountFor("/tmp/mitschnitt-dev", isDefaultRoot: false);
        Assert.Matches("^secrets-[0-9a-f]{12}$", custom);
        Assert.NotEqual(custom, KeychainSecretStore.AccountFor("/tmp/anderer", isDefaultRoot: false));
    }

    [Fact]
    public void Unsicherer_Kontoname_wird_abgelehnt()
    {
        Assert.Throws<ArgumentException>(() => new KeychainSecretStore(_runner, "a\" -w \"x", NullLogger<KeychainSecretStore>.Instance));
    }

    [Fact]
    public void Kaputter_Eintrag_gilt_als_nicht_lesbar()
    {
        _keychain.Stored = "kein base64 ###";

        Assert.Null(Store().Get("a"));
        Assert.Null(KeychainSecretStore.Decode("kein base64 ###"));
    }
}
