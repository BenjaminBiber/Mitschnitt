using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Channels;

public sealed class CoverageReaderTests : TempDatabase
{
    private readonly FakeTimeProvider _time = new(T0);
    private readonly long _ki;
    private readonly long _hof;
    private readonly long _run;
    private int _next;

    public CoverageReaderTests()
    {
        _ki = Database.AddChannel("KI");
        _hof = Database.AddChannel("Hof");
        _run = new RunRepository(Database).Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0 });
    }

    private SourceRepository Sources => new(Database);

    private CoverageView View => new CoverageReader(
        new ChannelRepository(Database), Sources, new SourceChannelRepository(Database), new CoverageRepository(Database),
        Database.Scopes(new SettingsStore(Path.Combine(Path.GetDirectoryName(Database.Path)!, "settings.json")), _time),
        new SourceBlockRepository(Database), _time).Get();

    private long AddSource(string name, long[]? channels = null, bool enabled = true, string? error = null, DateTimeOffset? created = null)
    {
        var id = Sources.Add(new Source { Type = SourceType.Feed, Value = $"https://{name}.example/feed", Label = name, Enabled = enabled, LastError = error, CreatedAt = created ?? T0.AddDays(-1) });
        new SourceChannelRepository(Database).SetForSource(id, channels ?? []);
        return id;
    }

    private void Deliver(long? source, int count, int above, long? searchChannel = null, bool scored = true, int ageDays = 1, long? inChannel = null)
    {
        for (var i = 0; i < count; i++)
        {
            var key = $"k{++_next}";
            var candidate = new CandidateRepository(Database).Add(new Candidate { TopicKey = key, RunId = _run, Kind = CandidateKind.Other, Origin = CandidateOrigin.Auto });
            new FindingRepository(Database).AddIfNew(new Finding
            {
                SourceId = source, ChannelId = searchChannel, ExternalId = key, Url = $"https://x.example/{key}", Title = key, Text = "", FetchPath = FetchPath.Direct,
                FirstSeenAt = T0.AddDays(-ageDays), CandidateId = candidate,
            });
            if (scored)
            {
                new CandidateRepository(Database).SetClassification(new CandidateRepository(Database).Get(candidate)! with { Score = 50, ScoredAt = T0, ScoredRunId = _run });
                new ChannelItemRepository(Database).Upsert(new ChannelItem { ChannelId = inChannel ?? searchChannel ?? _ki, CandidateId = candidate, Score = i < above ? 80 : 20, InterestIds = [], ScoredAt = T0 });
            }
        }
    }

    private ChannelCoverage Channel(long id) => View.Channels.Single(c => c.Id == id);

    [Fact]
    public void Vierzig_geliefert_eine_ueber_der_Schwelle_ist_viel_Rauschen()
    {
        var noisy = AddSource("laut", [_ki]);
        Deliver(noisy, 40, 1);
        Deliver(noisy, 3, 3, ageDays: 8); // vor dem Zeitraum

        var row = Assert.Single(Channel(_ki).Rows);

        Assert.Equal((noisy, 40, 1, false), (row.SourceId!.Value, row.Delivered, row.AboveThreshold, row.ForAll));
        Assert.Equal(["NOISY"], row.Flags);
        Assert.Empty(Channel(_hof).Rows);
    }

    [Fact]
    public void Wenig_oder_noch_nicht_eingeordnet_ist_kein_Rauschen()
    {
        Deliver(AddSource("klein", [_ki]), 19, 0);
        Deliver(AddSource("wartend", [_ki]), 60, 0, scored: false);
        Deliver(AddSource("gut", [_ki]), 40, 2);

        Assert.All(Channel(_ki).Rows, r => Assert.Empty(r.Flags));
        Assert.Equal(["gut", "wartend", "klein"], Channel(_ki).Rows.Select(r => r.Name));
    }

    [Fact]
    public void Quelle_fuer_alle_steht_ueberall_und_ist_nur_ohne_jeden_Treffer_Rauschen()
    {
        var all = AddSource("alle");
        Deliver(all, 25, 5, inChannel: _hof);

        Assert.Equal((25, 0), (Channel(_ki).Rows[0].Delivered, Channel(_ki).Rows[0].AboveThreshold));
        Assert.Equal((25, 5), (Channel(_hof).Rows[0].Delivered, Channel(_hof).Rows[0].AboveThreshold));
        Assert.All(View.Channels, c => Assert.True(c.Rows[0].ForAll));
        Assert.Empty(Channel(_ki).Rows[0].Flags);
    }

    [Fact]
    public void Still_Fehler_aus_und_gesperrt()
    {
        AddSource("still", [_ki], created: T0.AddDays(-15));
        AddSource("neu", [_ki], created: T0.AddDays(-13));
        var error = AddSource("fehler", [_ki]);
        Sources.RecordFetch(error, null, T0.AddDays(-2), null);
        Sources.RecordFetch(error, null, T0, "HTTP 500");
        AddSource("aus", [_ki], enabled: false, created: T0.AddDays(-30));
        AddSource("gesperrt", [_ki]);
        new SourceBlockRepository(Database).Add(new SourceBlock { Kind = SourceBlockKind.Domain, Value = "gesperrt.example", CreatedAt = T0 });

        var rows = Channel(_ki).Rows.ToDictionary(r => r.Name);

        Assert.Equal(["SILENT"], rows["still"].Flags);
        Assert.Empty(rows["neu"].Flags);
        Assert.Equal(["ERROR"], rows["fehler"].Flags);
        Assert.Equal((T0.AddDays(-2), "HTTP 500"), (rows["fehler"].LastSuccessAt!.Value, rows["fehler"].LastError));
        Assert.Equal(["OFF"], rows["aus"].Flags);
        Assert.Equal(["BLOCKED"], rows["gesperrt"].Flags);
    }

    [Fact]
    public void Unversorgt_ohne_nutzbare_Quelle_und_Suchauftrag_zaehlt_wie_eine_Quelle()
    {
        AddSource("aus", [_ki], enabled: false);
        Assert.True(Channel(_ki).Unsupplied);
        Assert.True(Channel(_hof).Unsupplied);

        var channels = new ChannelRepository(Database);
        channels.Update(channels.Get(_hof)! with { SearchEnabled = true });
        channels.RecordSearch(_hof, T0, null);
        Deliver(null, 3, 2, searchChannel: _hof);

        var hof = Channel(_hof);
        Assert.False(hof.Unsupplied);
        Assert.Equal(("Suchauftrag", 3, 2, T0), (hof.Rows[0].Name, hof.Rows[0].Delivered, hof.Rows[0].AboveThreshold, hof.Rows[0].LastSuccessAt!.Value));
        Assert.Null(hof.Rows[0].SourceId);
    }
}
