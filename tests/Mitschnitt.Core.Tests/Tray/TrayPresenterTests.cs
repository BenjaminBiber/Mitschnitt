using Mitschnitt.Core.Episodes;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Tray;

namespace Mitschnitt.Core.Tests.Tray;

public sealed class TrayPresenterTests
{
    private static readonly TimeZoneInfo _berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    private static AppStatus Status(bool enabled = true) => new() { Enabled = enabled, OnboardingCompleted = true };

    [Fact]
    public void Normal_mit_naechster_Folge()
    {
        // Dienstag, 10.03.2026 06:00 Ortszeit.
        var status = Status() with { NextRunAt = new DateTimeOffset(2026, 3, 10, 5, 0, 0, TimeSpan.Zero) };

        var tray = TrayPresenter.From(status, _berlin);

        Assert.Equal(TrayIconState.Normal, tray.State);
        Assert.Equal("Mitschnitt – nächste Folge Di 06:00", tray.ToolTip);
        Assert.True(tray.CanStartRun);
        Assert.True(tray.Enabled);
        Assert.False(tray.HasLatestEpisode);
    }

    [Fact]
    public void Aktiver_Lauf_zeigt_Schritt_und_sperrt_Start()
    {
        var status = Status() with { ActiveRun = new RunProgressPayload { RunId = 1, Status = "RUNNING", Step = "ANALYZE", Item = "3/6" } };

        var tray = TrayPresenter.From(status, _berlin);

        Assert.Equal(TrayIconState.Running, tray.State);
        Assert.Equal("Mitschnitt – Lauf: Analysiere 3/6", tray.ToolTip);
        Assert.False(tray.CanStartRun);
    }

    [Fact]
    public void Abgeschaltet()
    {
        var tray = TrayPresenter.From(Status(enabled: false), _berlin);

        Assert.Equal(TrayIconState.Disabled, tray.State);
        Assert.Equal("Mitschnitt – abgeschaltet", tray.ToolTip);
        Assert.False(tray.Enabled);
        Assert.True(tray.CanStartRun);
    }

    [Theory]
    [InlineData("FAILED", "Mitschnitt – letzter Lauf abgebrochen")]
    [InlineData("BLOCKED", "Mitschnitt – letzter Lauf blockiert")]
    public void Fehler_oder_Anmeldung_noetig(string runStatus, string tip)
    {
        var status = Status() with { LastRun = new LastRunInfo { Id = 2, Status = runStatus, StartedAt = DateTimeOffset.UnixEpoch } };

        var tray = TrayPresenter.From(status, _berlin);

        Assert.Equal(TrayIconState.Error, tray.State);
        Assert.Equal(tip, tray.ToolTip);
    }

    [Fact]
    public void Letzte_Folge_nur_mit_Audio()
    {
        var episode = new EpisodeSummary
        {
            Id = 1, RunId = 1, Kind = "FULL", Title = "T", Hook = "H", CreatedAt = DateTimeOffset.UnixEpoch, TopicCount = 3, IsNothing = false, UsesFallbackVoice = false,
            AudioUrl = "https://media.mitschnitt.invalid/1.mp3",
        };

        Assert.True(TrayPresenter.From(Status() with { LatestEpisode = episode }, _berlin).HasLatestEpisode);
        Assert.False(TrayPresenter.From(Status() with { LatestEpisode = episode with { AudioUrl = null } }, _berlin).HasLatestEpisode);
    }
}
