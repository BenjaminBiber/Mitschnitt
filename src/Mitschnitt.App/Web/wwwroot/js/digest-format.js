// Überblick ohne DOM: Kennzeichen je Meldung, Fakten im Kopf, Bewertung übernehmen (specs/002-themenkanaele/contracts/bridge.md).
import { formatDate, formatNumber, formatShortDateTime } from "./format.js";
import { safeHttpUrl } from "./episode-format.js";

/** Ab so vielen Kanälen steht oben eine Sprungliste. */
export const JUMP_FROM = 8;
/** Ab so vielen Kanälen sind die Abschnitte zunächst zugeklappt. */
export const COLLAPSE_FROM = 20;

const count = (n, one, many) => (n === 1 ? one : many.replace("#", formatNumber(n)));

/** Zeile unter der Erklärung: zuletzt aktualisiert, nächster Termin, wartende Meldungen. */
export function digestFacts(data, options = {}) {
  if (!data) return [];
  const facts = [data.updatedAt ? `Aktualisiert ${formatShortDateTime(data.updatedAt, options)}` : "Noch nie aktualisiert"];
  if (!data.enabled) facts.push("Nach Zeitplan abgeschaltet");
  else if (data.nextRunAt) facts.push(`Nächstes Mal ${formatShortDateTime(data.nextRunAt, options)}`);
  if (data.pending > 0) facts.push(count(data.pending, "1 Meldung wartet auf Einordnung", "# Meldungen warten auf Einordnung"));
  return facts;
}

/** Was gerade läuft, soweit es den Überblick betrifft: "idle", "starting", "overview" oder "podcast". */
export function digestActivity(status, starting = false) {
  if (starting) return "starting";
  if (!status?.activeRun) return "idle";
  return status.activeRun.kind === "OVERVIEW" ? "overview" : "podcast";
}

/** Text und Sperre des Knopfs „Jetzt aktualisieren“. */
export function refreshButton(activity) {
  switch (activity) {
    case "starting": return { label: "Startet …", busy: true, disabled: true, title: "Überblick wird gestartet" };
    case "overview": return { label: "Wird aktualisiert …", busy: true, disabled: true, title: "Der Überblick wird gerade aktualisiert" };
    case "podcast": return { label: "Jetzt aktualisieren", busy: false, disabled: true, title: "Der laufende Podcast-Lauf aktualisiert den Überblick mit" };
    default: return { label: "Jetzt aktualisieren", busy: false, disabled: false, title: "Quellen jetzt abrufen und einordnen" };
  }
}

/** Datum einer Meldung; ohne Angabe der Quelle zählt, wann sie zuerst gesehen wurde, und das steht dabei. */
export function itemDate(item, options = {}) {
  return item.dated ? formatDate(item.date, options) : `ohne Datum, gesehen ${formatDate(item.date, options)}`;
}

/** Quellen einer Meldung [{ label, url }]; ungültige Adressen fallen weg. */
export function itemSources(item) {
  return (Array.isArray(item?.sources) ? item.sources : []).flatMap((source) => {
    const url = safeHttpUrl(source?.url);
    return url ? [{ label: source.label || url, url }] : [];
  });
}

/** Kennzeichen einer Meldung. */
export function itemBadges(item) {
  const badges = [];
  if (item.providerCount > 1) badges.push({ label: `${item.providerCount} unabhängige Quellen`, kind: "accent" });
  if (item.isUpdate) badges.push({ label: "Neues zum Thema", kind: "warn" });
  return badges;
}

/** Hinweis statt Meldungen: { text, link: "themen" | "quellen" | null } oder null, wenn es Meldungen gibt. */
export function channelHint(channel) {
  if (!channel.active) return { text: "Kanal ist pausiert. Solange sammelt er nichts.", link: "themen" };
  if (channel.unsupplied) return { text: "Kanal ist unversorgt: Keine Quelle liefert für ihn.", link: "quellen" };
  if (channel.items.length === 0) return { text: "Nichts Neues über der Schwelle.", link: null };
  return null;
}

/** "3 Meldungen" bzw. "10 von 24 Meldungen", wenn gekürzt wurde. */
export function channelCount(channel) {
  const shown = channel.items.length;
  if (channel.total > shown) return `${formatNumber(shown)} von ${formatNumber(channel.total)} Meldungen`;
  return count(shown, "1 Meldung", "# Meldungen");
}

const mapItems = (data, candidateId, patch) => (!data ? data : {
  ...data,
  channels: data.channels.map((channel) => (channel.items.some((item) => item.candidateId === candidateId)
    ? { ...channel, items: channel.items.map((item) => (item.candidateId === candidateId ? { ...item, ...patch } : item)) }
    : channel)),
});

/** Übernimmt eine Bewertung; dieselbe Meldung kann in mehreren Kanälen stehen. */
export const withItemRating = (data, candidateId, rating, ratingReason = null) => mapItems(data, candidateId, { rating, ratingReason });

/** Merkt eine Meldung als vorgemerkt. */
export const withItemTipped = (data, candidateId) => mapItems(data, candidateId, { tipped: true });
