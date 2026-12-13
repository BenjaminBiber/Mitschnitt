using Mitschnitt.Core.Settings;

namespace Mitschnitt.Core.Tests.Settings;

public sealed class SettingsValidatorTests
{
    private readonly SettingsValidator _validator = new(path => path == @"C:\Vorhanden");

    [Fact]
    public void Defaults_sind_gueltig()
    {
        Assert.Empty(_validator.Validate(new AppSettings()));
    }

    [Fact]
    public void Mindestens_ein_Wochentag()
    {
        var settings = new AppSettings { Schedule = new ScheduleSettings { Days = [] } };

        Assert.Contains(_validator.Validate(settings), e => e.Contains("Wochentag"));
    }

    [Fact]
    public void Doppelte_Wochentage_sind_ungueltig()
    {
        var settings = new AppSettings { Schedule = new ScheduleSettings { Days = [DayOfWeek.Monday, DayOfWeek.Monday] } };

        Assert.Single(_validator.Validate(settings));
    }

    [Theory]
    [InlineData("6:00")]
    [InlineData("24:00")]
    [InlineData("12:60")]
    [InlineData("abc")]
    public void Uhrzeit_muss_HH_mm_sein(string time)
    {
        var settings = new AppSettings { Schedule = new ScheduleSettings { Time = time } };

        Assert.Contains(_validator.Validate(settings), e => e.Contains("HH:mm"));
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(240, true)]
    [InlineData(241, false)]
    public void Vorlauf_0_bis_240(int lead, bool valid)
    {
        var settings = new AppSettings { Schedule = new ScheduleSettings { LeadMinutes = lead } };

        Assert.Equal(valid, _validator.Validate(settings).Count == 0);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public void MaxTopics_1_bis_10(int maxTopics, bool valid)
    {
        var settings = new AppSettings { MaxTopics = maxTopics, ShowcaseSlots = 0 };

        Assert.Equal(valid, _validator.Validate(settings).Count == 0);
    }

    [Fact]
    public void ShowcaseSlots_hoechstens_MaxTopics()
    {
        Assert.Empty(_validator.Validate(new AppSettings { MaxTopics = 3, ShowcaseSlots = 3 }));
        Assert.Contains(
            _validator.Validate(new AppSettings { MaxTopics = 3, ShowcaseSlots = 4 }),
            e => e.Contains("Projekt-Plätze darf"));
    }

    [Fact]
    public void Negative_Limits_sind_ungueltig()
    {
        var settings = new AppSettings { Limits = new LimitSettings { ElevenLabsCreditsPerMonth = -1, XUsdPerMonth = -0.5m } };

        Assert.Equal(2, _validator.Validate(settings).Count);
    }

    [Fact]
    public void Limits_null_sind_gueltig()
    {
        var settings = new AppSettings { Limits = new LimitSettings { ElevenLabsCreditsPerMonth = 0, XUsdPerMonth = 0 } };

        Assert.Empty(_validator.Validate(settings));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData(@"C:\Vorhanden", true)]
    [InlineData(@"C:\Fehlt", false)]
    public void Ausgabeordner_existiert_oder_ist_leer(string? folder, bool valid)
    {
        var settings = new AppSettings { OutputFolder = folder };

        Assert.Equal(valid, _validator.Validate(settings).Count == 0);
    }

    [Fact]
    public void Bereiche_aus_dem_Schema_werden_geprueft()
    {
        var settings = new AppSettings
        {
            FreshnessDays = 0,
            MinScore = 101,
            MaxDialogueSeconds = 59,
            MaxClosingSeconds = 181,
            MaxEpisodeChars = 20001,
            Limits = new LimitSettings { WarnAtPercent = 0 },
            XApi = new XApiSettings { MaxPostsPerSource = 4, MaxPostsPerRun = 1001 },
        };

        Assert.Equal(8, _validator.Validate(settings).Count);
    }

    [Fact]
    public void Jeder_Schritt_braucht_ein_Modell()
    {
        var settings = new AppSettings { Models = new ModelSettings { Script = " " } };

        Assert.Contains(_validator.Validate(settings), e => e.Contains("Modell"));
    }

    [Fact]
    public void ElevenLabs_braucht_beide_Stimmen_Windows_nicht()
    {
        var elevenLabs = new AppSettings { Speech = new SpeechSettings { VoiceB = "" } };
        var windows = new AppSettings { Speech = new SpeechSettings { Provider = SpeechProvider.Windows, VoiceB = "" } };

        Assert.Contains(_validator.Validate(elevenLabs), e => e.Contains("Stimmen"));
        Assert.Empty(_validator.Validate(windows));
    }
}
