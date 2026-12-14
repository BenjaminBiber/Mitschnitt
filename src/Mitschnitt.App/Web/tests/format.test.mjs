import { test } from "node:test";
import assert from "node:assert/strict";
import { formatDate, formatDateTime, formatShortDateTime, formatDuration, formatElapsed, formatNumber, formatPercent, formatUsd } from "../wwwroot/js/format.js";

// Intl kann geschützte Leerzeichen liefern; für den Vergleich vereinheitlichen.
const plain = (text) => text.replace(/[  ]/g, " ");
const tz = { timeZone: "Europe/Berlin" };

test("Datum deutsch mit Wochentag", () => {
  assert.equal(formatDate("2026-12-08T05:00:00Z", tz), "Di., 08.12.2026");
});

test("Datum und Uhrzeit deutsch", () => {
  assert.equal(plain(formatDateTime("2026-12-08T05:00:00Z", tz)), "Di., 08.12.2026, 06:00");
});

test("kurzes Datum für Listen: heute, gestern, im Jahr ohne Jahreszahl", () => {
  const now = new Date("2026-12-14T10:00:00Z");
  const short = (value) => plain(formatShortDateTime(value, { now, ...tz }));
  assert.equal(short("2026-12-14T05:02:00Z"), "heute 06:02");
  assert.equal(short("2026-12-13T22:30:00Z"), "gestern 23:30");
  assert.equal(short("2026-12-11T05:02:00Z"), "Fr. 11.12., 06:02");
  assert.equal(short("2025-12-11T05:02:00Z"), "Do., 11.12.2025, 06:02");
  assert.equal(formatShortDateTime(null), "–");
});

test("ungültiges oder fehlendes Datum wird zum Strich", () => {
  for (const value of [null, undefined, "", "kein Datum"]) {
    assert.equal(formatDate(value), "–");
    assert.equal(formatDateTime(value), "–");
  }
});

test("Dauer als m:ss bzw. h:mm:ss", () => {
  assert.equal(formatDuration(372), "6:12");
  assert.equal(formatDuration(5), "0:05");
  assert.equal(formatDuration(3723), "1:02:03");
  assert.equal(formatDuration(59.6), "1:00");
  assert.equal(formatDuration(-1), "–");
  assert.equal(formatDuration(null), "–");
});

test("Laufzeit in ms, s und min", () => {
  assert.equal(formatElapsed(850), "850 ms");
  assert.equal(formatElapsed(12000), "12 s");
  assert.equal(formatElapsed(185000), "3 min 5 s");
  assert.equal(formatElapsed(120000), "2 min");
  assert.equal(formatElapsed(NaN), "–");
});

test("Zahlen mit deutschem Tausender- und Dezimaltrennzeichen", () => {
  assert.equal(formatNumber(12345), "12.345");
  assert.equal(formatNumber(1234.5, { decimals: 1 }), "1.234,5");
  assert.equal(formatNumber(undefined), "–");
});

test("Prozent und Dollar", () => {
  assert.equal(plain(formatPercent(0.82)), "82 %");
  assert.equal(plain(formatPercent(0.125, { decimals: 1 })), "12,5 %");
  assert.equal(plain(formatUsd(0.4234)), "0,42 $");
  assert.equal(formatPercent(null), "–");
});

test("Datum ist auf beiden Engines gleich zusammengesetzt (Komma nach dem Wochentag, 24 Stunden)", () => {
  assert.equal(formatDate("2026-12-13T05:00:00Z", tz), "So., 13.12.2026");
  assert.equal(formatDateTime("2026-05-04T22:30:00Z", tz), "Di., 05.05.2026, 00:30");
});
