using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Interests;

/// <summary>Ein Themenbereich mit seinen Kacheln und seinem Quellen-Paket.</summary>
/// <param name="Key">Schlüssel in <c>interests.area</c>, z. B. <c>ki</c>.</param>
/// <param name="Name">Anzeigename.</param>
/// <param name="Description">Ein Satz für die Oberfläche.</param>
/// <param name="Audience">Blickwinkel des Hörers für die Prompts: wer zuhört und was für ihn zählt.</param>
/// <param name="Tiles">Vorgegebene Themenkacheln (Name, Beschreibung).</param>
/// <param name="Sources">Empfohlene Quellen; werden nur auf Wunsch angelegt.</param>
public sealed record TopicArea(
    string Key,
    string Name,
    string Description,
    string Audience,
    IReadOnlyList<(string Name, string Description)> Tiles,
    IReadOnlyList<Source> Sources);
