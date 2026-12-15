namespace Mitschnitt.Core.Interests;

/// <summary>Vorlage eines Themenkanals mit ihren Kacheln; Quellenvorschläge kommen aus <see cref="SourceCatalogData"/>.</summary>
/// <param name="Key">Schlüssel in <c>channels.template_key</c>, z. B. <c>ki</c>.</param>
/// <param name="Name">Anzeigename.</param>
/// <param name="Description">Ein Satz für die Oberfläche.</param>
/// <param name="Audience">Blickwinkel des Hörers für die Prompts: wer zuhört und was für ihn zählt.</param>
/// <param name="Tiles">Vorgegebene Themenkacheln (Name, Beschreibung).</param>
public sealed record TopicArea(
    string Key,
    string Name,
    string Description,
    string Audience,
    IReadOnlyList<(string Name, string Description)> Tiles);
