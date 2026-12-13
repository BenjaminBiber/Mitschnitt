using System.Security.Cryptography;
using System.Text;
using Mitschnitt.Platform.Windows;

namespace Mitschnitt.Platform.Tests.Windows;

/// <summary>
/// Bestehende Installationen haben ihre Schlüssel mit der Entropie <c>NewsPlug.secrets.v1</c> verschlüsselt. Ändert sich
/// die Entropie, sind sie nicht mehr lesbar – diese Tests schlagen dann fehl.
/// </summary>
public sealed class DpapiSecretProtectorTests
{
    private static readonly byte[] _legacyEntropy = Encoding.UTF8.GetBytes("NewsPlug.secrets.v1");

    [Fact]
    public void Liest_mit_der_bisherigen_Entropie_verschluesselte_Daten()
    {
        var plain = Encoding.UTF8.GetBytes("{\"elevenlabs\":\"sk-test\"}");
        var legacy = ProtectedData.Protect(plain, _legacyEntropy, DataProtectionScope.CurrentUser);

        Assert.Equal(plain, new DpapiSecretProtector().Unprotect(legacy));
    }

    [Fact]
    public void Verschluesselt_mit_der_bisherigen_Entropie()
    {
        var plain = Encoding.UTF8.GetBytes("geheim");
        var stored = new DpapiSecretProtector().Protect(plain);

        Assert.Equal(plain, ProtectedData.Unprotect(stored, _legacyEntropy, DataProtectionScope.CurrentUser));
    }
}
