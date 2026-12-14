namespace Mitschnitt.Core.Abstractions;

/// <summary>
/// Schlüssel externer Dienste (ElevenLabs, X, Reddit, GitHub, Telegram), verschlüsselt abgelegt (research.md › R12).
/// Werte gehen nie in Logs oder zurück in die Bridge.
/// </summary>
public interface ISecretStore
{
    /// <summary>Wert zum Dienst oder <c>null</c>, wenn keiner hinterlegt ist.</summary>
    string? Get(string service);

    /// <summary>Ob zum Dienst ein Wert hinterlegt ist.</summary>
    bool Has(string service);

    /// <summary>Hinterlegt oder ersetzt den Wert zum Dienst.</summary>
    void Set(string service, string value);

    /// <summary>Entfernt den Wert zum Dienst.</summary>
    void Clear(string service);
}
