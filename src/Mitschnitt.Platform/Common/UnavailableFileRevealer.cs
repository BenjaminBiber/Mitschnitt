using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Platform.Common;

/// <summary>Kein Dateimanager angebunden; „Im Ordner zeigen“ meldet, dass es nicht geht.</summary>
public sealed class UnavailableFileRevealer : IFileRevealer
{
    /// <inheritdoc />
    public void Reveal(string path) =>
        throw new InvalidOperationException("Auf diesem System lässt sich der Ordner noch nicht öffnen.");
}
