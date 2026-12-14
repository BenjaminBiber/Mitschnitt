namespace Mitschnitt.Core.Delivery;

/// <summary>Zustellung einer fertigen Folge über einen weiteren Weg, z. B. Telegram (FR-054).</summary>
public interface IEpisodeDelivery
{
    /// <summary>
    /// Stellt die Folge zu, falls der Weg eingeschaltet ist. Liefert einen Hinweis für den Lauf, wenn etwas fehlschlug
    /// oder entfiel, sonst null. Wirft nur bei Abbruch über <paramref name="cancellationToken"/>.
    /// </summary>
    Task<string?> DeliverAsync(long episodeId, CancellationToken cancellationToken);
}
