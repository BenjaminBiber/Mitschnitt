// Reine Logik des Bereichs „Themen“: Gruppierung, Gewichtsanzeige, Liste nach Änderungen fortschreiben.

/** Teilt { items } in vorgegebene Kacheln und eigene Themen. */
export function splitInterests(list) {
  const items = Array.isArray(list?.items) ? list.items : [];
  return { tiles: items.filter((item) => item.predefined), own: items.filter((item) => !item.predefined) };
}

/**
 * Kacheln je Themenbereich: [{ key, name, description, suggestTotal, suggestMissing, tiles, selected }] in der Reihenfolge der
 * Bereiche. Kacheln ohne bekannten Bereich landen in einer Gruppe „Weitere“ (key null) am Ende. Ohne Bereiche: [].
 */
export function groupByArea(list) {
  const areas = Array.isArray(list?.areas) ? list.areas : [];
  if (areas.length === 0) return [];
  const { tiles } = splitInterests(list);
  const known = new Set(areas.map((area) => area.key));
  const groups = areas.map((area) => {
    const own = tiles.filter((item) => item.area === area.key);
    return { ...area, tiles: own, selected: own.filter((item) => item.selected).length };
  });
  const rest = tiles.filter((item) => !known.has(item.area));
  if (rest.length > 0) {
    groups.push({ key: null, name: "Weitere", description: null, suggestTotal: 0, suggestMissing: 0, tiles: rest, selected: rest.filter((item) => item.selected).length });
  }
  return groups;
}

/** Name des Bereichs zu einem Schlüssel oder null. */
export function areaName(list, key) {
  const areas = Array.isArray(list?.areas) ? list.areas : [];
  return areas.find((area) => area.key === key)?.name ?? null;
}

/**
 * Beschriftung des Knopfs „Alle Vorschläge für meine Themen übernehmen“ eines Bereichs; null, wenn es für die gewählten
 * Themen des Bereichs keine Quellenvorschläge gibt (z. B. nichts gewählt).
 */
export function suggestLabel(area) {
  const total = Number(area?.suggestTotal ?? 0), missing = Number(area?.suggestMissing ?? 0);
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

/** Stufen der Wichtigkeit eines Themenbereichs (Bridge: LOW, NORMAL, HIGH). */
export const AREA_PRIORITIES = [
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

/** Setzt die Wichtigkeit eines Bereichs in der Liste. */
export function withAreaPriority(list, key, priority) {
  if (!list || !Array.isArray(list.areas)) return list;
  return { ...list, areas: list.areas.map((area) => (area.key === key ? { ...area, priority } : area)) };
}

/** Entfernt ein Thema aus der Liste. */
export function withoutInterest(list, id) {
  if (!list || !Array.isArray(list.items)) return list;
  return { ...list, items: list.items.filter((item) => item.id !== id) };
}
