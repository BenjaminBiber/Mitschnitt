// Texte und Rechnungen rund um den Bereich „Verbrauch“ und das Ereignis usage.warning. Ohne DOM.
import { formatNumber, formatPercent, formatUsd } from "./format.js";

const MONTH = /^(\d{4})-(0[1-9]|1[0-2])$/;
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
