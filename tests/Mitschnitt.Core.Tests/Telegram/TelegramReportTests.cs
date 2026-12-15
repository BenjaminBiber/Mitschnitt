using System.Text.Json.Nodes;
using Mitschnitt.Core.Episodes;
using Mitschnitt.Core.Telegram;

namespace Mitschnitt.Core.Tests.Telegram;

public sealed class TelegramReportTests
{
    private static readonly DateTimeOffset _created = new(2026, 12, 15, 5, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Bericht_mit_Kopf_Themen_Belegen_Links_und_Einsatzidee()
    {
        var detail = Detail(
            Topic(2, "Zweites", "Zweite Zusammenfassung"),
            Topic(1, "MCP <Server> & Tools", "Kurz & knapp", isMain: true, isShowcase: true,
                facts: """[{"text":"Läuft lokal","sourceUrl":"https://example.com/a?x=1&y=2"},{"text":"Ohne Quelle"},{"text":"Böse","sourceUrl":"javascript:alert(1)"}]""",
                questions: """["Wie teuer?"]""",
                background: """[{"question":"Was ist MCP?","answer":"Ein Protokoll für <Tools>.","sourceUrl":"https://modelcontextprotocol.io/"},{"question":"Ohne Beleg?","answer":"Nein"}]""",
                links: """[{"type":"REPO","url":"https://github.com/x/y","label":"Repo"},{"url":"ftp://x"}]""",
                sources: """["https://www.heise.de/news/1","https://www.heise.de/news/1","https://blog.example.org/p"]""",
                suggestion: """{"projectName":"Mitschnitt","area":"Pipeline","idea":"Server einbinden","benefit":"Weniger Code"}"""));

        var messages = TelegramReport.Build(detail, TimeZoneInfo.Utc);

        var text = Assert.Single(messages);
        Assert.StartsWith("<b>Mitschnitt · 15.12.2026</b>\n<b>Folge &lt;1&gt;</b>\n<i>Hook &amp; mehr</i>\n\n<b>1 · MCP &lt;Server&gt; &amp; Tools</b>\n<i>Hauptthema · Showcase</i>", text);
        Assert.True(text.IndexOf("1 · MCP", StringComparison.Ordinal) < text.IndexOf("2 · Zweites", StringComparison.Ordinal));
        Assert.Contains("Kurz &amp; knapp", text);
        Assert.Contains("<b>Einsatzidee für Mitschnitt</b>\nServer einbinden\n<i>Wo:</i> Pipeline\n<i>Was es bringt:</i> Weniger Code", text);
        Assert.Contains("• Läuft lokal <a href=\"https://example.com/a?x=1&amp;y=2\">Quelle</a>", text);
        Assert.Contains("• Ohne Quelle\n", text);
        Assert.Contains("• Böse\n", text);
        Assert.DoesNotContain("javascript", text);
        Assert.Contains("<b>Hintergrund</b>\n• <i>Was ist MCP?</i> – Ein Protokoll für &lt;Tools&gt;. <a href=\"https://modelcontextprotocol.io/\">Quelle</a>", text);
        Assert.DoesNotContain("Ohne Beleg?", text);
        Assert.True(text.IndexOf("<b>Belege</b>", StringComparison.Ordinal) < text.IndexOf("<b>Hintergrund</b>", StringComparison.Ordinal));
        Assert.Equal(1, text.Split("<b>Hintergrund</b>").Length - 1);
        Assert.Contains("<b>Offene Fragen</b>\n• Wie teuer?", text);
        Assert.Contains("<b>Links</b>\n• <a href=\"https://github.com/x/y\">Repo</a>", text);
        Assert.DoesNotContain("ftp://", text);
        Assert.Contains("<b>Quellen:</b> <a href=\"https://www.heise.de/news/1\">heise.de</a> · <a href=\"https://blog.example.org/p\">blog.example.org</a>", text);
    }

    [Fact]
    public void Kanal_und_Art_je_Meldung_und_Kanaele_ohne_Platz()
    {
        var detail = Detail(
            Topic(1, "Groß", "Lang") with { ChannelName = "Hof & Feld", IsMain = true },
            Topic(2, "Klein", "Ein Satz.", sources: """["https://www.heise.de/news/1"]""") with { ChannelName = "KI", Depth = "BRIEF" }) with
        {
            MissingChannels = ["Garten", "<Tech>"],
        };

        var text = Assert.Single(TelegramReport.Build(detail, TimeZoneInfo.Utc));

        Assert.Contains("<b>1 · Groß</b>\n<i>Hof &amp; Feld · Vertieft · Hauptthema</i>", text);
        Assert.Contains("<b>2 · Klein</b>\n<i>KI · Kurzmeldung</i>\nEin Satz.\n<b>Quellen:</b> <a href=\"https://www.heise.de/news/1\">heise.de</a>", text);
        Assert.EndsWith("<i>Diesmal ohne Platz: Garten, &lt;Tech&gt;</i>", text);
    }

    [Fact]
    public void Langer_Bericht_wird_an_Themengrenzen_unter_dem_Limit_verteilt()
    {
        var topics = Enumerable.Range(1, 6).Select(i => Topic(i, $"Thema {i}", new string('x', 1500))).ToArray();

        var messages = TelegramReport.Build(Detail(topics), TimeZoneInfo.Utc);

        Assert.True(messages.Count >= 3);
        Assert.All(messages, m => Assert.True(m.Length <= TelegramReport.MaxMessageLength, $"{m.Length} Zeichen"));
        Assert.All(messages.Skip(1), m => Assert.StartsWith("<b>", m));
        Assert.Equal(6, messages.Sum(m => m.Split("· Thema ").Length - 1));
    }

    [Fact]
    public void Ueberlange_Texte_werden_nach_dem_Maskieren_gekuerzt()
    {
        var detail = Detail(Topic(1, "Viel", new string('&', 5000), facts: $$"""[{"text":"{{new string('<', 3000)}}"}]"""));

        var messages = TelegramReport.Build(detail, TimeZoneInfo.Utc);

        Assert.All(messages, m => Assert.True(m.Length <= TelegramReport.MaxMessageLength));
        var all = string.Join("\n", messages);
        Assert.Contains("&amp;…", all);
        Assert.Contains("&lt;…", all);
        Assert.DoesNotContain("&am…", all);
    }

    [Theory]
    [InlineData("a&b", 10, "a&amp;b")]
    [InlineData("abcdef", 4, "abc…")]
    [InlineData("a&&&", 7, "a&amp;…")]
    [InlineData("  x\u0007y  ", 10, "x y")]
    public void Escape_maskiert_und_kuerzt(string text, int max, string expected)
    {
        Assert.Equal(expected, TelegramReport.Escape(text, max));
    }

    [Fact]
    public void Ein_zu_grosser_Block_wird_an_Zeilen_geteilt()
    {
        var block = new[] { "<b>Kopf</b>", new string('a', 30), new string('b', 30), new string('c', 30) };

        var messages = TelegramReport.Pack([block], 70);

        Assert.Equal(["<b>Kopf</b>\n" + new string('a', 30), new string('b', 30) + "\n" + new string('c', 30)], messages);
    }

    [Fact]
    public void Flaute_und_Audio_Beschriftung()
    {
        var summary = Detail().Episode;

        Assert.Equal("<b>Mitschnitt · 15.12.2026</b>\nDiesmal nichts", TelegramReport.Nothing(summary, TimeZoneInfo.Utc, "Diesmal nichts"));
        Assert.Equal("<b>Folge &lt;1&gt;</b>\nHook &amp; mehr", TelegramReport.AudioCaption(summary));
        var longHook = summary with { Hook = new string('h', 2000) };
        Assert.True(TelegramReport.AudioCaption(longHook).Length <= TelegramReport.MaxCaptionLength);
    }

    internal static EpisodeDetail Detail(params EpisodeTopicView[] topics) => new()
    {
        Episode = new EpisodeSummary
        {
            Id = 7, RunId = 3, Kind = "FULL", Title = "Folge <1>", Hook = "Hook & mehr", CreatedAt = _created, DurationSeconds = 372,
            TopicCount = topics.Length, IsNothing = false, UsesFallbackVoice = false,
        },
        Script = [],
        Topics = topics,
        Notes = [],
    };

    internal static EpisodeTopicView Topic(
        int position, string title, string summary, bool isMain = false, bool isShowcase = false, string facts = "[]", string questions = "[]",
        string links = "[]", string sources = "[]", string? suggestion = null, string background = "[]") => new()
        {
            Id = position, Position = position, Title = title, Summary = summary, IsMain = isMain, IsShowcase = isShowcase,
            Facts = JsonNode.Parse(facts)!.AsArray(),
            Background = JsonNode.Parse(background)!.AsArray(),
            OpenQuestions = JsonNode.Parse(questions)!.AsArray(),
            Links = JsonNode.Parse(links)!.AsArray(),
            SourceUrls = JsonNode.Parse(sources)!.AsArray(),
            Suggestion = suggestion is null ? null : JsonNode.Parse(suggestion)!.AsObject(),
        };
}
