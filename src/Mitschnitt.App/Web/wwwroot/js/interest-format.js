// Reine Logik des Bereichs „Themen“: Gruppierung je Kanal, Schwellen, Gewichtsanzeige, Liste nach Änderungen fortschreiben.

/**
 * Themen je Kanal: [{ ...kanal, tiles, own, selected }] in der Reihenfolge der Kanäle; tiles sind vorgegebene Kacheln,
 * own eigene Themen, selected die Zahl der gewählten. Ohne Kanäle: [].
 */
export function groupByChannel(list) {
  const channels = Array.isArray(list?.channels) ? list.channels : [];
  const items = Array.isArray(list?.items) ? list.items : [];
  return channels.map((channel) => {
    const mine = items.filter((item) => item.channelId === channel.id);
    return {
      ...channel,
      tiles: mine.filter((item) => item.predefined), own: mine.filter((item) => !item.predefined),
      selected: mine.filter((item) => item.selected).length,
    };
  });
}

/**
 * Beschriftung des Knopfs „Alle Vorschläge für meine Themen übernehmen“ eines Kanals; null, wenn es für die gewählten
 * Themen des Kanals keine Quellenvorschläge gibt (z. B. nichts gewählt).
 */
export function suggestLabel(channel) {
  const total = Number(channel?.suggestTotal ?? 0), missing = Number(channel?.suggestMissing ?? 0);
  if (total <= 0) return null;
  if (missing <= 0) return "Vorschläge übernommen";
  return missing === total ? `Alle Vorschläge für meine Themen übernehmen (${total})` : `Fehlende Vorschläge übernehmen (${missing} neu)`;
}

/** „n von m ausgewählt“. */
export function selectionLabel(list) {
  const items = Array.isArray(list?.items) ? list.items : [];
  return `${items.filter((item) => item.selected).length} von ${items.length} ausgewählt`;
}

/** Gewicht mit deutschem Komma, mindestens eine Nachkommastelle: 1 → „1,0“, 1.15 → „1,15“. */
export function weightLabel(weight) {
  const value = Number(weight);
  if (!Number.isFinite(value)) return "–";
  const text = (Math.round(value * 100) / 100).toFixed(2);
  return (text.endsWith("0") ? text.slice(0, -1) : text).replace(".", ",");
}

/** Setzt ein geändertes Thema in die Liste; unbekannte IDs werden angehängt. */
export function withInterest(list, item) {
  const items = Array.isArray(list?.items) ? list.items : [];
  const exists = items.some((entry) => entry.id === item.id);
  return { ...list, items: exists ? items.map((entry) => (entry.id === item.id ? item : entry)) : [...items, item] };
}

/** Stufen der Wichtigkeit eines Kanals (Bridge: LOW, NORMAL, HIGH). */
export const CHANNEL_PRIORITIES = [
  { id: "LOW", label: "Weniger" },
  { id: "NORMAL", label: "Normal" },
  { id: "HIGH", label: "Wichtig" },
];

/** Erklärung einer Stufe für den Tooltip. */
export function priorityHint(priority) {
  if (priority === "HIGH") return "Wichtig: zwei feste Plätze je Folge, Themen ranken höher (× 1,4), Schwerpunkt im Hörerprofil.";
  if (priority === "LOW") return "Weniger: kein fester Platz, Themen ranken niedriger (× 0,7) und kommen nur mit hoher Punktzahl in die Folge.";
  return "Normal: ein fester Platz je Folge, sofern es ein passendes Thema mit Mindestpunktzahl gibt.";
}

/** Eigene Schwellen eines Kanals; leer heißt allgemeine Einstellung. */
export const CHANNEL_LIMITS = [
  { key: "minScore", label: "Mindestpunktzahl (0–100)", min: 0, max: 100 },
  { key: "freshnessDays", label: "Höchstalter in Tagen (1–30)", min: 1, max: 30 },
  { key: "maxOverviewItems", label: "Meldungen im Überblick (1–50)", min: 1, max: 50 },
  { key: "maxBriefs", label: "Kurzmeldungen je Folge (0–10)", min: 0, max: 10 },
];

/** Wert eines Schwellenfelds: leer → null, sonst die Zahl (die App prüft die Grenzen). */
export function limitValue(text) {
  const value = String(text ?? "").trim();
  return value === "" ? null : Number(value);
}

/** Setzt einen geänderten Kanal in die Liste; ein neuer wird angehängt. */
export function withChannel(list, channel) {
  const channels = Array.isArray(list?.channels) ? list.channels : [];
  const exists = channels.some((entry) => entry.id === channel.id);
  return { ...list, channels: exists ? channels.map((entry) => (entry.id === channel.id ? channel : entry)) : [...channels, channel] };
}

/** Text der Rückfrage vor dem Löschen eines Kanals. */
export function deleteChannelMessage(channel) {
  const sole = Number(channel?.soleSourceCount ?? 0);
  const sources = sole === 0 ? "Deine Quellen bleiben erhalten."
    : sole === 1 ? "Eine Quelle gehört nur zu diesem Kanal; sie bleibt erhalten und gilt danach für alle Kanäle."
      : `${sole} Quellen gehören nur zu diesem Kanal; sie bleiben erhalten und gelten danach für alle Kanäle.`;
  return `Kanal „${channel?.name}“ mit seinen Themen löschen? ${sources} Erschienene Folgen bleiben unverändert.`;
}

/** Entfernt ein Thema aus der Liste. */
export function withoutInterest(list, id) {
  if (!list || !Array.isArray(list.items)) return list;
  return { ...list, items: list.items.filter((item) => item.id !== id) };
}
