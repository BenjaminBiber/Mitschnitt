// Reine Logik des Bereichs „Themen“: Gruppierung, Gewichtsanzeige, Liste nach Änderungen fortschreiben.

/** Teilt { items } in vorgegebene Kacheln und eigene Themen. */
export function splitInterests(list) {
  const items = Array.isArray(list?.items) ? list.items : [];
  return { tiles: items.filter((item) => item.predefined), own: items.filter((item) => !item.predefined) };
}

/**
 * Kacheln je Themenbereich: [{ key, name, description, packTotal, packMissing, tiles, selected }] in der Reihenfolge der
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
    groups.push({ key: null, name: "Weitere", description: null, packTotal: 0, packMissing: 0, tiles: rest, selected: rest.filter((item) => item.selected).length });
  }
  return groups;
}

/** Name des Bereichs zu einem Schlüssel oder null. */
export function areaName(list, key) {
  const areas = Array.isArray(list?.areas) ? list.areas : [];
  return areas.find((area) => area.key === key)?.name ?? null;
}

/** Beschriftung des Knopfs für das Quellen-Paket eines Bereichs; null, wenn der Bereich kein Paket hat. */
export function packLabel(area) {
  const total = Number(area?.packTotal ?? 0), missing = Number(area?.packMissing ?? 0);
  if (total <= 0) return null;
  if (missing <= 0) return "Quellen-Paket vollständig";
  return missing === total ? `Quellen-Paket hinzufügen (${total})` : `Quellen-Paket ergänzen (${missing} neu)`;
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

/** Entfernt ein Thema aus der Liste. */
export function withoutInterest(list, id) {
  if (!list || !Array.isArray(list.items)) return list;
  return { ...list, items: list.items.filter((item) => item.id !== id) };
}
