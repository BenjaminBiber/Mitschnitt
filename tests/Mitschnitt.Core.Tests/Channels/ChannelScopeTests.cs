using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Channels;

public sealed class ChannelScopeTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);

    private static Channel Channel(long id, bool active = true, int? days = null) =>
        new() { Id = id, Name = $"K{id}", Active = active, FreshnessDays = days, CreatedAt = Now };

    private static ChannelScope Scope(params Channel[] channels) => new(
        channels,
        new Dictionary<long, IReadOnlyList<long>> { [10] = [1], [11] = [1, 2] },
        [],
        SourceBlocklist.Load(null),
        new AppSettings { FreshnessDays = 7 },
        Now);

    private static Finding Finding(long? source, int ageDays = 1, FetchPath path = FetchPath.Direct, long? channel = null, string id = "x") => new()
    {
        SourceId = source, ChannelId = channel, ExternalId = id, Url = "https://example.com/x", Title = "T", Text = "", FetchPath = path,
        PublishedAt = Now.AddDays(-ageDays), FirstSeenAt = Now,
    };

    private static long[] Allowed(ChannelScope scope, params Finding[] findings) => [.. scope.Allowed(findings).Select(c => c.Id)];

    [Fact]
    public void Zugeordnete_Quellen_gelten_nur_fuer_ihre_aktiven_Kanaele_andere_fuer_alle()
    {
        var scope = Scope(Channel(1), Channel(2), Channel(3, active: false));

        Assert.Equal([1], Allowed(scope, Finding(10)));
        Assert.Equal([1, 2], Allowed(scope, Finding(11)));
        Assert.Equal([1, 2], Allowed(scope, Finding(12)));
        Assert.False(Scope(Channel(2)).ServesAny(10));
        Assert.True(scope.ServesAny(10));
        Assert.False(Scope(Channel(1, active: false)).ServesAny(12));
    }

    [Fact]
    public void Jeder_Kanal_hat_sein_eigenes_Aktualitaetsfenster()
    {
        var scope = Scope(Channel(1, days: 2), Channel(2));

        Assert.Equal([2], Allowed(scope, Finding(12, ageDays: 5)));
        Assert.Empty(Allowed(scope, Finding(12, ageDays: 9)));
        Assert.Equal(Now.AddDays(-7), scope.EarliestFresh);
    }

    [Fact]
    public void Tipps_gelten_fuer_alle_Kanaele_und_werden_nie_zu_alt() =>
        Assert.Equal([1, 2], Allowed(Scope(Channel(1), Channel(2)), Finding(null, ageDays: 100, path: FetchPath.Tip)));

    [Fact]
    public void Suchauftrag_gehoert_nur_seinem_Kanal_auch_nach_dessen_Loeschen_keinem_anderen()
    {
        var scope = Scope(Channel(1), Channel(2));

        Assert.Equal([2], Allowed(scope, Finding(null, channel: 2, id: ChannelScope.SearchPrefix + "https://a.example")));
        Assert.Empty(Allowed(scope, Finding(null, id: ChannelScope.SearchPrefix + "https://a.example")));
        Assert.Equal([1, 2], Allowed(scope, Finding(null)));
    }
}
