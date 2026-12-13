namespace Mitschnitt.Core.Abstractions;

/// <summary>Ver- und Entschlüsselung der Schlüsseldatei; in der App über DPAPI (CurrentUser).</summary>
public interface ISecretProtector
{
    /// <summary>Verschlüsselt die Klartextbytes.</summary>
    byte[] Protect(byte[] plain);

    /// <summary>Entschlüsselt die verschlüsselten Bytes.</summary>
    byte[] Unprotect(byte[] protectedData);
}
