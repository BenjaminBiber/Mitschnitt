// Deutsche Formatierung für Datum, Dauer und Zahlen. Zeitzone ist die des Rechners, außer timeZone wird übergeben.

const LOCALE = "de-DE";

function toDate(value) {
  if (value === null || value === undefined || value === "") {
    return null;
  }
  const date = value instanceof Date ? value : new Date(value);
  return Number.isNaN(date.getTime()) ? null : date;
}

/**
 * Teile eines Datums in deutscher Schreibweise. Zusammengesetzt wird selbst, weil Chromium und WebKit
 * verschiedene Trennzeichen setzen („So., 13.12.2026“ gegen „So. 13.12.2026“, plan-mac-windows.md › 12.2).
 */
function dateParts(date, timeZone, withTime) {
  const options = { weekday: "short", day: "2-digit", month: "2-digit", year: "numeric", timeZone };
  if (withTime) {
    Object.assign(options, { hour: "2-digit", minute: "2-digit", hourCycle: "h23" });
  }
  const parts = Object.fromEntries(new Intl.DateTimeFormat(LOCALE, options).formatToParts(date).map((part) => [part.type, part.value]));
  const weekday = parts.weekday.endsWith(".") ? parts.weekday : `${parts.weekday}.`;
  return { ...parts, weekday };
}

/** "Di., 10.12.2026" */
export function formatDate(value, { timeZone } = {}) {
  const date = toDate(value);
  if (!date) return "–";
  const p = dateParts(date, timeZone, false);
  return `${p.weekday}, ${p.day}.${p.month}.${p.year}`;
}

/** "Di., 10.12.2026, 06:00" */
export function formatDateTime(value, { timeZone } = {}) {
  const date = toDate(value);
  if (!date) return "–";
  const p = dateParts(date, timeZone, true);
  return `${p.weekday}, ${p.day}.${p.month}.${p.year}, ${p.hour}:${p.minute}`;
}

/** Kurz für Listen: "heute 06:02", "gestern 06:02", im selben Jahr "Fr. 11.12., 06:02", sonst wie formatDateTime. */
export function formatShortDateTime(value, { now = new Date(), timeZone } = {}) {
  const date = toDate(value);
  if (!date) return "–";
  const p = dateParts(date, timeZone, true);
  const day = (d) => { const q = dateParts(d, timeZone, false); return `${q.year}-${q.month}-${q.day}`; };
  const time = `${p.hour}:${p.minute}`;
  if (day(date) === day(now)) return `heute ${time}`;
  if (day(date) === day(new Date(now.getTime() - 86400000))) return `gestern ${time}`;
  if (p.year === dateParts(now, timeZone, false).year) return `${p.weekday} ${p.day}.${p.month}., ${time}`;
  return formatDateTime(date, { timeZone });
}

/** Sekunden als "6:12" bzw. "1:02:03". */
export function formatDuration(seconds) {
  if (typeof seconds !== "number" || !Number.isFinite(seconds) || seconds < 0) return "–";
  const total = Math.round(seconds);
  const h = Math.floor(total / 3600);
  const m = Math.floor((total % 3600) / 60);
  const s = total % 60;
  const ss = String(s).padStart(2, "0");
  return h > 0 ? `${h}:${String(m).padStart(2, "0")}:${ss}` : `${m}:${ss}`;
}

/** Millisekunden als "850 ms", "12 s" oder "3 min 5 s". */
export function formatElapsed(ms) {
  if (typeof ms !== "number" || !Number.isFinite(ms) || ms < 0) return "–";
  if (ms < 1000) return `${Math.round(ms)} ms`;
  const total = Math.round(ms / 1000);
  if (total < 60) return `${total} s`;
  const m = Math.floor(total / 60);
  const s = total % 60;
  return s === 0 ? `${m} min` : `${m} min ${s} s`;
}

/** "12.345" bzw. "1.234,5" */
export function formatNumber(value, { decimals = 0 } = {}) {
  if (typeof value !== "number" || !Number.isFinite(value)) return "–";
  return new Intl.NumberFormat(LOCALE, { minimumFractionDigits: decimals, maximumFractionDigits: decimals }).format(value);
}

/** Anteil 0..1 als "82 %". */
export function formatPercent(ratio, { decimals = 0 } = {}) {
  if (typeof ratio !== "number" || !Number.isFinite(ratio)) return "–";
  return new Intl.NumberFormat(LOCALE, { style: "percent", minimumFractionDigits: decimals, maximumFractionDigits: decimals }).format(ratio);
}

/** Betrag in US-Dollar wie von Claude gemeldet: "0,42 $". */
export function formatUsd(value) {
  if (typeof value !== "number" || !Number.isFinite(value)) return "–";
  return new Intl.NumberFormat(LOCALE, { style: "currency", currency: "USD", minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(value);
}
