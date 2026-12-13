// Reine Logik des Bereichs „Themen“: Gruppierung, Gewichtsanzeige, Liste nach Änderungen fortschreiben.

/** Teilt { items } in vorgegebene Kacheln und eigene Themen. */
export function splitInterests(list) {
  const items = Array.isArray(list?.items) ? list.items : [];
  return { tiles: items.filter((item) => item.predefined), own: items.filter((item) => !item.predefined) };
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
