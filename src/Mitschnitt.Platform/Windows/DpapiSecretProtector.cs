using System.Security.Cryptography;
using System.Text;
using Mitschnitt.Core.Abstractions;

namespace Mitschnitt.Platform.Windows;

/// <summary>DPAPI mit Bereich <see cref="DataProtectionScope.CurrentUser"/>.</summary>
public sealed class DpapiSecretProtector : ISecretProtector
{
    // Der alte Name bleibt: Mit anderer Entropie wären gespeicherte Schlüssel nicht mehr lesbar.
    private static readonly byte[] _entropy = Encoding.UTF8.GetBytes("NewsPlug.secrets.v1");

    public byte[] Protect(byte[] plain) => ProtectedData.Protect(plain, _entropy, DataProtectionScope.CurrentUser);

    public byte[] Unprotect(byte[] protectedData) => ProtectedData.Unprotect(protectedData, _entropy, DataProtectionScope.CurrentUser);
}
