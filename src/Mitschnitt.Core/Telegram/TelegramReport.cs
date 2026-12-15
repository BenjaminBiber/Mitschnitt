using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Mitschnitt.Core.Episodes;

namespace Mitschnitt.Core.Telegram;

/// <summary>
/// Bericht einer Folge zum Lesen in Telegram (research.md › R15): Kopf mit Datum, Titel und Aufhänger, danach je Thema
/// Kanal, Art und Kennzeichen, Zusammenfassung, Einsatzvorschlag, Belege mit Quellenlink, offene Fragen, Ressourcen- und Quellenlinks.
/// Alle Texte stammen aus Quellen und werden HTML-maskiert und gekürzt; Links nur mit <c>http(s)</c>. Der Bericht wird an
/// Thema-, sonst an Zeilengrenzen auf Nachrichten mit höchstens <see cref="MaxMessageLength"/> Zeichen verteilt.
/// </summary>
public static partial class TelegramReport
{
    /// <summary>Höchstlänge einer Nachricht samt Auszeichnung; Telegram erlaubt 4096 Zeichen ohne sie.</summary>
    public const int MaxMessageLength = 4000;

    /// <summary>Höchstlänge einer Audio-Beschriftung samt Auszeichnung; Telegram erlaubt 1024 Zeichen ohne sie.</summary>
    public const int MaxCaptionLength = 1000;

    /// <summary>Absender im Kopf und Interpret der Audio.</summary>
    public const string Performer = "Mitschnitt";

    private const int MaxListItems = 8;
    private const int MaxUrlLength = 500;
    private const int MaxSourcesLength = 1500;

    /// <summary>Nachrichten des Berichts in Reihenfolge; nie leer.</summary>
    public static IReadOnlyList<string> Build(EpisodeDetail detail, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(detail);
        ArgumentNullException.ThrowIfNull(zone);

        var head = new List<string>
        {
            $"<b>{Escape(Performer)} · {DateText(detail.Episode.CreatedAt, zone)}</b>",
            $"<b>{Escape(detail.Episode.Title, 400)}</b>",
        };
        if (!string.IsNullOrWhiteSpace(detail.Episode.Hook))
        {
            head.Add($"<i>{Escape(detail.Episode.Hook, 1200)}</i>");
        }

        var blocks = new List<IReadOnlyList<string>> { head };
        var topics = detail.Topics.OrderBy(t => t.Position).ToList();
        for (var i = 0; i < topics.Count; i++)
        {
            blocks.Add(Topic(topics[i], i + 1));
        }

        if (detail.MissingChannels.Count > 0)
        {
            blocks.Add([$"<i>Diesmal ohne Platz: {Escape(string.Join(", ", detail.MissingChannels), 1000)}</i>"]);
        }

        return Pack(blocks, MaxMessageLength);
    }

    /// <summary>Kurzer Hinweis bei Flaute.</summary>
    public static string Nothing(EpisodeSummary episode, TimeZoneInfo zone, string message)
    {
        ArgumentNullException.ThrowIfNull(episode);
        ArgumentNullException.ThrowIfNull(zone);
        return $"<b>{Escape(Performer)} · {DateText(episode.CreatedAt, zone)}</b>\n{Escape(message, 500)}";
    }

    /// <summary>Beschriftung der Audio: Titel und Aufhänger.</summary>
    public static string AudioCaption(EpisodeSummary episode)
    {
        ArgumentNullException.ThrowIfNull(episode);
        var title = $"<b>{Escape(episode.Title, 300)}</b>";
        return string.IsNullOrWhiteSpace(episode.Hook)
            ? title
            : $"{title}\n{Escape(episode.Hook, MaxCaptionLength - title.Length - 1)}";
    }

    /// <summary>Maskiert <c>&amp;</c>, <c>&lt;</c>, <c>&gt;</c> und <c>"</c>.</summary>
    public static string Escape(string text) => Escape(text, int.MaxValue);

    /// <summary>
    /// Maskiert wie <see cref="Escape(string)"/> und kürzt so, dass das Ergebnis höchstens <paramref name="maxLength"/> Zeichen
    /// hat; gekürzt endet es mit „…“. Steuerzeichen außer Zeilenumbrüchen werden zu Leerzeichen.
    /// </summary>
    public static string Escape(string text, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(text);
        var builder = new StringBuilder(text.Length + 16);
        var cut = -1;
        foreach (var c in text.Trim())
        {
            var part = c switch
            {
                '&' => "&amp;",
                '<' => "&lt;",
                '>' => "&gt;",
                '"' => "&quot;",
                '\n' => "\n",
                _ when char.IsControl(c) => " ",
                _ => c.ToString(),
            };
            if (cut < 0 && builder.Length + part.Length > maxLength - 1)
            {
                cut = builder.Length;
            }

            builder.Append(part);
        }

        return builder.Length <= maxLength ? builder.ToString() : builder.ToString(0, cut).TrimEnd() + "…";
    }

    /// <summary>Absolute <c>http(s)</c>-Adresse oder null.</summary>
    public static string? SafeUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaxUrlLength
            || !System.Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != System.Uri.UriSchemeHttps && uri.Scheme != System.Uri.UriSchemeHttp))
        {
            return null;
        }

        return uri.AbsoluteUri;
    }

    /// <summary>
    /// Verteilt Blöcke auf Nachrichten: ganze Blöcke, getrennt durch eine Leerzeile, solange sie passen; ein zu großer
    /// Block wird an Zeilengrenzen geteilt, eine zu lange Zeile hart gekürzt.
    /// </summary>
    public static IReadOnlyList<string> Pack(IEnumerable<IReadOnlyList<string>> blocks, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        var messages = new List<string>();
        var current = new StringBuilder();

        void Flush()
        {
            if (current.Length > 0)
            {
                messages.Add(current.ToString());
                current.Clear();
            }
        }

        void Append(string text, string separator)
        {
            if (current.Length > 0 && current.Length + separator.Length + text.Length > maxLength)
            {
                Flush();
            }

            if (current.Length > 0)
            {
                current.Append(separator);
            }

            current.Append(text);
        }

        foreach (var block in blocks)
        {
            var lines = block.Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Length > maxLength ? Shorten(l, maxLength) : l).ToList();
            if (lines.Count == 0)
            {
                continue;
            }

            var whole = string.Join('\n', lines);
            if (whole.Length <= maxLength)
            {
                Append(whole, "\n\n");
                continue;
            }

            Append(lines[0], "\n\n");
            foreach (var line in lines.Skip(1))
            {
                Append(line, "\n");
            }
        }

        Flush();
        return messages.Count == 0 ? [$"<b>{Performer}</b>"] : messages;
    }

    /// <summary>Zu lange Zeile (kommt bei den Kürzungen oben nicht vor): ohne Auszeichnung, an einer Zeichengrenze gekürzt.</summary>
    private static string Shorten(string line, int maxLength)
    {
        var plain = TagPattern().Replace(line, "");
        if (plain.Length <= maxLength)
        {
            return plain;
        }

        var cut = maxLength - 1;
        var amp = plain.LastIndexOf('&', cut - 1);
        if (amp >= 0 && plain.IndexOf(';', amp) >= cut)
        {
            cut = amp;
        }

        return plain[..cut] + "…";
    }

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex TagPattern();

    private static IReadOnlyList<string> Topic(EpisodeTopicView topic, int number)
    {
        var lines = new List<string>();
        var badges = Badges(topic);
        lines.Add($"<b>{number.ToString(CultureInfo.InvariantCulture)} · {Escape(topic.Title, 400)}</b>"
            + (badges.Length > 0 ? $"\n<i>{badges}</i>" : ""));
        if (!string.IsNullOrWhiteSpace(topic.Summary))
        {
            lines.Add(Escape(topic.Summary, 3000));
        }

        if (Suggestion(topic.Suggestion) is { } suggestion)
        {
            lines.Add(suggestion);
        }

        var facts = Items(topic.Facts).Select(fact =>
        {
            var text = Str(fact, "text");
            if (text is null)
            {
                return null;
            }

            var url = SafeUrl(Str(fact, "sourceUrl"));
            return $"• {Escape(text, 1200)}" + (url is null ? "" : $" {Link(url, "Quelle")}");
        }).OfType<string>().Take(MaxListItems).ToList();
        if (facts.Count > 0)
        {
            lines.Add("<b>Belege</b>");
            lines.AddRange(facts);
        }

        // Hintergrund ist Einordnung aus allgemeinen Quellen, nicht die Meldung selbst: eigener Abschnitt.
        var background = Items(topic.Background).Select(item =>
        {
            var question = Str(item, "question");
            var answer = Str(item, "answer");
            var url = SafeUrl(Str(item, "sourceUrl"));
            return question is null || answer is null || url is null
                ? null
                : $"• <i>{Escape(question, 300)}</i> – {Escape(answer, 900)} {Link(url, "Quelle")}";
        }).OfType<string>().Take(MaxListItems).ToList();
        if (background.Count > 0)
        {
            lines.Add("<b>Hintergrund</b>");
            lines.AddRange(background);
        }

        var questions = topic.OpenQuestions.Select(q => q is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text) ? text : null)
            .OfType<string>().Take(MaxListItems).Select(q => $"• {Escape(q, 600)}").ToList();
        if (questions.Count > 0)
        {
            lines.Add("<b>Offene Fragen</b>");
            lines.AddRange(questions);
        }

        var links = Items(topic.Links).Select(link =>
        {
            var url = SafeUrl(Str(link, "url"));
            return url is null ? null : $"• {Link(url, Str(link, "label") ?? Host(url))}";
        }).OfType<string>().Take(MaxListItems).ToList();
        if (links.Count > 0)
        {
            lines.Add("<b>Links</b>");
            lines.AddRange(links);
        }

        var sources = new StringBuilder();
        foreach (var url in topic.SourceUrls.Select(s => s is JsonValue value && value.TryGetValue<string>(out var text) ? SafeUrl(text) : null)
            .OfType<string>().Distinct(StringComparer.Ordinal).Take(MaxListItems))
        {
            var link = Link(url, Host(url));
            if (sources.Length > 0 && sources.Length + link.Length > MaxSourcesLength)
            {
                break;
            }

            sources.Append(sources.Length > 0 ? " · " : "").Append(link);
        }

        if (sources.Length > 0)
        {
            lines.Add($"<b>Quellen:</b> {sources}");
        }

        return lines;
    }

    private static string? Suggestion(JsonObject? suggestion)
    {
        var idea = suggestion is null ? null : Str(suggestion, "idea");
        if (idea is null)
        {
            return null;
        }

        var project = Str(suggestion!, "projectName");
        var builder = new StringBuilder(project is null ? "<b>Einsatzidee</b>" : $"<b>Einsatzidee für {Escape(project, 120)}</b>");
        builder.Append('\n').Append(Escape(idea, 1000));
        if (Str(suggestion!, "area") is { } area)
        {
            builder.Append("\n<i>Wo:</i> ").Append(Escape(area, 300));
        }

        if (Str(suggestion!, "benefit") is { } benefit)
        {
            builder.Append("\n<i>Was es bringt:</i> ").Append(Escape(benefit, 600));
        }

        return builder.ToString();
    }

    private static string Badges(EpisodeTopicView topic)
    {
        var badges = new List<string>();
        if (!string.IsNullOrWhiteSpace(topic.ChannelName))
        {
            badges.Add(Escape(topic.ChannelName, 120));
            badges.Add(topic.Depth == "BRIEF" ? "Kurzmeldung" : "Vertieft");
        }

        if (topic.IsMain)
        {
            badges.Add("Hauptthema");
        }

        if (topic.IsShowcase)
        {
            badges.Add("Showcase");
        }

        if (topic.IsUpdate)
        {
            badges.Add("Update");
        }

        if (topic.IsTip)
        {
            badges.Add("Tipp");
        }

        return string.Join(" · ", badges);
    }

    private static IEnumerable<JsonObject> Items(JsonArray array) => array.OfType<JsonObject>();

    private static string? Str(JsonObject item, string name) =>
        item[name] is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    private static string Link(string url, string label) => $"<a href=\"{Escape(url)}\">{Escape(label, 120)}</a>";

    private static string Host(string url) =>
        System.Uri.TryCreate(url, UriKind.Absolute, out var uri) ? (uri.Host.StartsWith("www.", StringComparison.Ordinal) ? uri.Host[4..] : uri.Host) : url;

    private static string DateText(DateTimeOffset createdAt, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(createdAt, zone).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
}
