using Mitschnitt.Core.Tray;
using Mitschnitt.Desktop.Tray;

namespace Mitschnitt.Desktop.Tests.Tray;

public sealed class TrayMenuModelTests
{
    private static TrayPresentation Ready(bool canStart = true, bool enabled = true, bool hasEpisode = true) =>
        new(TrayIconState.Normal, "Mitschnitt", canStart, enabled, hasEpisode);

    [Fact]
    public void Menue_hat_die_Punkte_aus_dem_Vertrag_in_Reihenfolge()
    {
        var headers = TrayMenuModel.Build(Ready()).Select(entry => entry.IsSeparator ? "—" : entry.Header);

        Assert.Equal(
            ["Öffnen", "Folge jetzt erzeugen", "Letzte Folge abspielen", "—", "Mitschnitt aktiv", "Nach Updates suchen", "—", "Beenden"],
            headers);
    }

    [Fact]
    public void Jeder_Punkt_loest_seine_Aktion_aus()
    {
        var actions = TrayMenuModel.Build(Ready()).Where(entry => !entry.IsSeparator).Select(entry => entry.Action);

        Assert.Equal(
            [TrayAction.Open, TrayAction.RunNow, TrayAction.PlayLatest, TrayAction.ToggleEnabled, TrayAction.CheckUpdates, TrayAction.Quit],
            actions);
    }

    [Fact]
    public void Folge_jetzt_erzeugen_ist_bei_aktivem_Lauf_gesperrt()
    {
        var entry = TrayMenuModel.Build(Ready(canStart: false)).Single(item => item.Action == TrayAction.RunNow);

        Assert.False(entry.IsEnabled);
    }

    [Fact]
    public void Letzte_Folge_abspielen_braucht_eine_Folge_mit_Audio()
    {
        Assert.False(TrayMenuModel.Build(Ready(hasEpisode: false)).Single(item => item.Action == TrayAction.PlayLatest).IsEnabled);
        Assert.True(TrayMenuModel.Build(Ready(hasEpisode: true)).Single(item => item.Action == TrayAction.PlayLatest).IsEnabled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Haken_an_Mitschnitt_aktiv_folgt_dem_Hauptschalter(bool enabled)
    {
        var entry = TrayMenuModel.Build(Ready(enabled: enabled)).Single(item => item.Action == TrayAction.ToggleEnabled);

        Assert.Equal(enabled, entry.IsChecked);
    }

    [Fact]
    public void Nur_der_Hauptschalter_ist_ein_Umschalter()
    {
        var toggles = TrayMenuModel.Build(Ready()).Where(entry => entry.IsChecked is not null).Select(entry => entry.Action);

        Assert.Equal([TrayAction.ToggleEnabled], toggles);
    }

    [Theory]
    [InlineData(TrayIconState.Normal, "tray-normal.ico", "menubar-normal.png")]
    [InlineData(TrayIconState.Running, "tray-running.ico", "menubar-running.png")]
    [InlineData(TrayIconState.Error, "tray-error.ico", "menubar-error.png")]
    [InlineData(TrayIconState.Disabled, "tray-disabled.ico", "menubar-disabled.png")]
    public void Symbol_je_Zustand(TrayIconState state, string tray, string menuBar)
    {
        Assert.Equal(tray, TrayMenuModel.IconFile(state, menuBar: false));
        Assert.Equal(menuBar, TrayMenuModel.IconFile(state, menuBar: true));
    }

    [Fact]
    public void Jedes_Symbol_liegt_in_der_Ausgabe()
    {
        foreach (var state in Enum.GetValues<TrayIconState>())
        {
            foreach (var menuBar in new[] { false, true })
            {
                var name = TrayMenuModel.IconFile(state, menuBar);
                var file = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Mitschnitt.App", "Assets", name);
                Assert.True(File.Exists(file), $"{name} fehlt.");
            }
        }
    }
}
