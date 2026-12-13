namespace Mitschnitt.Core.Bridge;

/// <summary>Fachlicher Fehler einer Anfrage; Code und Text gehen unverändert an die Oberfläche.</summary>
public sealed class BridgeException : Exception
{
    /// <summary>Erzeugt den Fehler mit einem der <see cref="BridgeErrorCodes"/> und einem Text für die Oberfläche.</summary>
    public BridgeException(string code, string message)
        : base(message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Code = code;
    }

    /// <summary>Einer der <see cref="BridgeErrorCodes"/>.</summary>
    public string Code { get; }
}
