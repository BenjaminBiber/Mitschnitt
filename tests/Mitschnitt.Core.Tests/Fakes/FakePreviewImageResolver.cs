using Mitschnitt.Core.Sources;

namespace Mitschnitt.Core.Tests.Fakes;

/// <summary><see cref="IPreviewImageResolver"/> für Tests: liefert ein festes Bild und hält die abgefragten Seiten fest.</summary>
public sealed class FakePreviewImageResolver(Uri? image = null) : IPreviewImageResolver
{
    /// <summary>Abgefragte Seiten.</summary>
    public List<Uri> Requests { get; } = [];

    public Task<Uri?> ResolveAsync(Uri pageUrl, CancellationToken cancellationToken = default)
    {
        lock (Requests)
        {
            Requests.Add(pageUrl);
        }

        return Task.FromResult(image);
    }
}
