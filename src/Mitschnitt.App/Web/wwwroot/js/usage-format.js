// Texte und Rechnungen rund um den Bereich „Verbrauch“ und das Ereignis usage.warning. Ohne DOM.
import { formatNumber, formatPercent, formatUsd } from "./format.js";

const MONTH = /^(\d{4})-(0[1-9]|1[0-2])$/;
const KIND_LABELS = { PODCAST: "Podcast", OVERVIEW: "Überblick" };
const SERVICE_LABELS = { ELEVENLABS: "ElevenLabs", X_API: "X (API)" };

/** Monat "2026-03" um delta Monate verschoben, z. B. („2026-01“, −1) → „2025-12“. Ungültiges bleibt unverändert. */
export function shiftMonth(month, delta) {
  const match = MONTH.exec(String(month ?? ""));
  if (!match) return month;
  const index = Number(match[1]) * 12 + (Number(match[2]) - 1) + delta;
  return `${String(Math.floor(index / 12)).padStart(4, "0")}-${String((index % 12) + 1).padStart(2, "0")}`;
}

/** "2026-03" als "März 2026". */
export function monthLabel(month) {
  const match = MONTH.exec(String(month ?? ""));
  if (!match) return "–";
  return new Intl.DateTimeFormat("de-DE", { month: "long", year: "numeric", timeZone: "UTC" }).format(new Date(Date.UTC(Number(match[1]), Number(match[2]) - 1, 1)));
}

/** Ob nach dem angezeigten noch ein späterer Monat gewählt werden darf (nie nach dem aktuellen). */
export const hasNextMonth = (month, currentMonth) => MONTH.test(month ?? "") && MONTH.test(currentMonth ?? "") && month < currentMonth;

/** Name einer Laufart; ohne Art Aufrufe außerhalb eines Laufs (Steckbriefe, Vorschläge). */
export const kindLabel = (kind) => KIND_LABELS[kind] ?? "Außerhalb eines Laufs";

/**
 * Zeilen „Verbrauch je Laufart“ aus claude.byKind mit Kosten je Lauf (null ohne Lauf oder ohne gemeldete Kosten).
 * Leer, solange nur eine Art vorkommt: Dann sagen die Kennzahlen darüber schon alles.
 */
export function kindRows(byKind) {
  const rows = (byKind ?? []).map((row) => ({
    ...row, label: kindLabel(row.kind), costPerRun: row.runs > 0 && typeof row.reportedCostUsd === "number" ? row.reportedCostUsd / row.runs : null,
  }));
  return rows.length > 1 || rows.some((row) => row.kind === "OVERVIEW") ? rows : [];
}

export const serviceLabel = (service) => SERVICE_LABELS[service] ?? service ?? "";

/** Menge eines Dienstes mit Einheit: "8.200 Credits" bzw. "2,50 $". */
export function formatAmount(value, unit) {
  if (unit === "USD") return formatUsd(value);
  const text = formatNumber(value);
  return unit === "CREDITS" ? `${text} Credits` : text;
}

/** Balkenfarbe eines Dienstes: ok, warn (Schwelle erreicht) oder full (Limit ausgeschöpft). */
export function meterLevel(service) {
  if (service.limit > 0 && service.used >= service.limit) return "full";
  return service.warningReached ? "warn" : "ok";
}

/** Balkenbreite in Prozent, auf 0–100 begrenzt. */
export function meterWidth(percent) {
  return typeof percent === "number" && Number.isFinite(percent) ? Math.min(100, Math.max(0, percent)) : 0;
}

/** "82 %" ohne Nachkommastellen, auch über 100 %. */
export const percentText = (percent) => formatPercent(typeof percent === "number" ? percent / 100 : null);

/** Text der Benachrichtigung für usage.warning nach contracts/ui-contract.md. */
export function warningText(event) {
  return `${serviceLabel(event?.service)}: ${formatNumber(event?.percent ?? 0)} % des Monatslimits verbraucht`;
}

/** Ob usage.warning die gezeigte Verbrauchsansicht betrifft (aktueller Monat). */
export const warningAffects = (report, event) => Boolean(report && event && report.month === report.currentMonth);

const columnKind = (status) => (status === "FAILED" || status === "BLOCKED" ? "failed" : status === "NOTHING" ? "nothing" : "ok");

/**
 * Säulen für „Kosten je Lauf“: [{ runId, status, startedAt, calls, cost, kind, runKind, share }], ältester Lauf zuerst, Aufrufe
 * außerhalb eines Laufs am Ende. kind: ok | failed | nothing; share ist der Anteil an der höchsten Säule (0…1).
 * Ohne gemeldete Kosten bleibt die Liste leer.
 */
export function costColumns(runs) {
  const rows = (runs ?? []).map((run) => ({
    runId: run.runId ?? null, status: run.status ?? null, startedAt: run.startedAt ?? null, calls: run.calls ?? 0,
    cost: typeof run.reportedCostUsd === "number" && Number.isFinite(run.reportedCostUsd) ? run.reportedCostUsd : 0,
    kind: columnKind(run.status), runKind: run.kind ?? "PODCAST",
  }));
  const max = Math.max(0, ...rows.map((row) => row.cost));
  if (max <= 0) return [];
  rows.sort((a, b) => (a.startedAt === null) - (b.startedAt === null) || String(a.startedAt).localeCompare(String(b.startedAt)) || (a.runId ?? 0) - (b.runId ?? 0));
  return rows.map((row) => ({ ...row, share: row.cost / max }));
}

/**
 * Balken für „Kosten je Schritt“ über alle Läufe: [{ step, cost, share, percent }], größter Posten zuerst.
 * share ist der Anteil am größten Posten (0…1), percent der gerundete Anteil an der Summe.
 */
export function costByStep(runs) {
  const sums = new Map();
  for (const run of runs ?? []) {
    for (const step of run.steps ?? []) {
      if (typeof step.reportedCostUsd === "number" && step.reportedCostUsd > 0) sums.set(step.step, (sums.get(step.step) ?? 0) + step.reportedCostUsd);
    }
  }
  const rows = [...sums].map(([step, cost]) => ({ step, cost })).sort((a, b) => b.cost - a.cost);
  const total = rows.reduce((sum, row) => sum + row.cost, 0);
  return rows.map((row) => ({ ...row, share: row.cost / rows[0].cost, percent: Math.round((row.cost / total) * 100) }));
}
