using Mitschnitt.Core.Abstractions;

namespace Mitschnitt.Platform.MacOS;

/// <summary>Lässt die Bytes unverändert; nur für <see cref="DevelopmentSecretStore"/>.</summary>
public sealed class PlainSecretProtector : ISecretProtector
{
    /// <inheritdoc />
    public byte[] Protect(byte[] plain) => plain;

    /// <inheritdoc />
    public byte[] Unprotect(byte[] protectedData) => protectedData;
}
