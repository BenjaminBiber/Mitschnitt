// Reine Logik der Quellenvorschläge (sources.suggestions): Gruppen je Kachel, Etiketten, Vorauswahl und Nutzdaten für
// sources.addMany. Vorschläge sind Daten; angelegt wird nur, was der Nutzer angehakt hat.

import { sourceTypeLabel } from "./onboarding-format.js";

const ACCESS = {
  free: { label: "frei", kind: "muted" },
  partial: { label: "teilweise Bezahlschranke", kind: "warn" },
  paid: { label: "kostenpflichtig", kind: "accent" },
};

/** Allgemeine Quellen eines Kanals stehen in dieser Gruppe. */
export const GENERAL_GROUP = "Allgemein";

/** Vergleichsschlüssel eines Vorschlags: Typ und Wert ohne Groß-/Kleinschreibung. */
export function suggestionKey(item) {
  return `${item?.type ?? ""}\u0000${String(item?.value ?? "").trim().toLowerCase()}`;
}

/** Etikett zum Zugang: { label, kind }. */
export function accessInfo(access) {
  return ACCESS[access] ?? ACCESS.free;
}

/** Kurzzeile unter dem Namen: „Feeds · frei · ungeprüft“. */
export function suggestionMeta(item) {
  const parts = [sourceTypeLabel(item?.type), accessInfo(item?.access).label];
  if (item?.checked === false) parts.push("ungeprüft");
  return parts.join(" · ");
}

/**
 * Gruppen für die Anzeige: [{ title, items }]; je Kachel in der Reihenfolge des ersten Auftretens, ein Vorschlag mit
 * mehreren Kacheln steht unter der ersten. Allgemeine Quellen (ohne Kachel) kommen zuletzt unter „Allgemein“.
 */
export function groupSuggestions(items) {
  const list = Array.isArray(items) ? items : [];
  const groups = new Map();
  for (const item of list) {
    const title = Array.isArray(item.tiles) && item.tiles.length > 0 ? item.tiles[0] : GENERAL_GROUP;
    if (!groups.has(title)) groups.set(title, []);
    groups.get(title).push(item);
  }
  const ordered = [...groups.entries()].filter(([title]) => title !== GENERAL_GROUP);
  if (groups.has(GENERAL_GROUP)) ordered.push([GENERAL_GROUP, groups.get(GENERAL_GROUP)]);
  return ordered.map(([title, entries]) => ({ title, items: entries }));
}

/**
 * Vorauswahl: alle noch fehlenden Vorschläge außer kostenpflichtigen und solchen, deren Prüfung fehlgeschlagen ist
 * (probe.ok === false bei Vorschlägen von Claude). Gibt die Schlüssel zurück.
 */
export function initialPicks(items) {
  const list = Array.isArray(items) ? items : [];
  return list.filter((item) => !item.exists && item.access !== "paid" && item.probe?.ok !== false).map(suggestionKey);
}

/** Schaltet einen Schlüssel in der Auswahl um und gibt die neue Auswahl zurück. */
export function togglePick(picks, key, on) {
  const set = new Set(Array.isArray(picks) ? picks : []);
  if (on) set.add(key);
  else set.delete(key);
  return [...set];
}

/** Nutzdaten für sources.addMany: nur angehakte und noch fehlende Vorschläge, mit den Kanälen, für die sie gelten. */
export function addManyPayload(items, picks) {
  const list = Array.isArray(items) ? items : [];
  const chosen = new Set(Array.isArray(picks) ? picks : []);
  return {
    items: list
      .filter((item) => !item.exists && chosen.has(suggestionKey(item)))
      .map((item) => ({ type: item.type, value: item.value, label: item.label ?? null, isShowcaseSource: item.isShowcaseSource ?? null, channelIds: item.channelIds ?? [] })),
  };
}

/** Nutzdaten für „alle übernehmen“: alle noch fehlenden Vorschläge. */
export function addAllPayload(items) {
  const list = Array.isArray(items) ? items : [];
  return addManyPayload(list, list.map(suggestionKey));
}

/** „3 Vorschläge, davon 1 schon eingetragen“. */
export function suggestionSummary(items) {
  const list = Array.isArray(items) ? items : [];
  const there = list.filter((item) => item.exists).length;
  const head = `${list.length} ${list.length === 1 ? "Vorschlag" : "Vorschläge"}`;
  return there > 0 ? `${head}, davon ${there} schon eingetragen` : head;
}

/** Meldung nach sources.addMany. */
export function addedMessage({ added = 0, skipped = 0 } = {}) {
  const head = added === 0 ? "Keine neue Quelle hinzugefügt" : `${added} ${added === 1 ? "Quelle" : "Quellen"} hinzugefügt`;
  return skipped > 0 ? `${head} – ${skipped} ${skipped === 1 ? "war" : "waren"} schon eingetragen.` : `${head}.`;
}
