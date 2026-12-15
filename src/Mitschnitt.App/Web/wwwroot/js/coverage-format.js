// Abdeckung und Quellenzuordnung ohne DOM (specs/002-themenkanaele/contracts/bridge.md › sources.coverage).
import { formatNumber, formatShortDateTime } from "./format.js";

/** Kennzeichen einer Zeile; die Reihenfolge der App bleibt. */
const FLAGS = {
  ERROR: { label: "Fehler", kind: "warn" },
  SILENT: { label: "Still", kind: "warn" },
  NOISY: { label: "Viel Rauschen", kind: "warn" },
  OFF: { label: "Aus", kind: "muted" },
  BLOCKED: { label: "Gesperrt", kind: "muted" },
};
const FLAG_HINTS = {
  ERROR: "Der letzte Abruf ist fehlgeschlagen.",
  SILENT: "Seit 14 Tagen kam nichts Neues.",
  NOISY: "Weniger als 5 % der Meldungen haben in irgendeinem Kanal die Schwelle erreicht.",
  OFF: "Diese Quelle ist ausgeschaltet.",
  BLOCKED: "Diese Quelle ist gesperrt.",
};

export const coverageFlags = (row) => (row.flags ?? []).flatMap((flag) => (FLAGS[flag] ? [{ ...FLAGS[flag], hint: FLAG_HINTS[flag] }] : []));

/** Summe eines Kanals: "42 geliefert · 7 über der Schwelle". */
export function coverageSummary(channel) {
  const sum = (key) => channel.rows.reduce((total, row) => total + row[key], 0);
  return `${formatNumber(sum("delivered"))} geliefert · ${formatNumber(sum("aboveThreshold"))} über der Schwelle`;
}

/** Auffällige Quellen eines Kanals; Ausgeschaltetes ist Absicht und zählt nicht. */
export const coverageProblems = (channel) => channel.rows.filter((row) => row.flags.some((flag) => flag === "ERROR" || flag === "SILENT" || flag === "NOISY")).length;

/** Letzter Erfolg, bei einem Fehler mit dessen Text. */
export function lastSuccessText(row, options) {
  const success = row.lastSuccessAt ? formatShortDateTime(row.lastSuccessAt, options) : "noch nie";
  return row.lastError ? `${success} · ${row.lastError}` : success;
}

/** Für welche Kanäle eine Quelle gilt: "Für alle Kanäle" oder die Namen. */
export function sourceChannelLabel(source, channels) {
  const names = (source.channelIds ?? []).flatMap((id) => channels.filter((c) => c.id === id).map((c) => c.name));
  return names.length === 0 ? "Für alle Kanäle" : names.join(", ");
}

/** Auswahl mit umgeschaltetem Eintrag, in der Reihenfolge von all. */
export function toggleId(ids, id, on, all) {
  const set = new Set(ids);
  if (on) set.add(id);
  else set.delete(id);
  return all.filter((entry) => set.has(entry));
}

/**
 * Warnung im Dialog „Quellen für <Kanal>“: Wer einer Quelle für alle Kanäle einen Kanal gibt, schränkt sie ein; wer ihr den
 * letzten nimmt, öffnet sie für alle. null, wenn beides nicht vorkommt.
 */
export function assignmentHint(channel, sources, picked) {
  const before = new Set(sources.filter((s) => (s.channelIds ?? []).includes(channel.id)).map((s) => s.id));
  const narrowed = sources.filter((s) => picked.includes(s.id) && (s.channelIds ?? []).length === 0).length;
  const widened = sources.filter((s) => before.has(s.id) && !picked.includes(s.id) && s.channelIds.length === 1).length;
  const count = (n) => (n === 1 ? "1 Quelle gilt" : `${n} Quellen gelten`);
  const parts = [];
  if (narrowed > 0) parts.push(`${count(narrowed)} bisher für alle Kanäle und danach nur noch für „${channel.name}“.`);
  if (widened > 0) parts.push(`${count(widened)} danach für alle Kanäle, weil kein anderer Kanal übrig bleibt.`);
  return parts.length > 0 ? parts.join(" ") : null;
}
