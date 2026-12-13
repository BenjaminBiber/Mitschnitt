using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Pipeline;

/// <summary>Direkte Quelle für Tests: liefert über <paramref name="fetch"/> und zählt die Abrufe je Quelle.</summary>
public sealed class FakeSource(IReadOnlyCollection<SourceType> types, Func<Source, SourceFetchResult> fetch) : ISource
{
    public IReadOnlyCollection<SourceType> Types { get; } = types;

    public Dictionary<long, int> Calls { get; } = [];

    public Task<SourceFetchResult> FetchAsync(Source source, CancellationToken cancellationToken = default)
    {
        Calls[source.Id] = Calls.GetValueOrDefault(source.Id) + 1;
        return Task.FromResult(fetch(source));
    }
}
