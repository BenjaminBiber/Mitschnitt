import { test } from "node:test";
import assert from "node:assert/strict";
import {
  formatAmount, hasNextMonth, meterLevel, meterWidth, monthLabel, percentText, serviceLabel, shiftMonth, warningAffects, warningText,
} from "../wwwroot/js/usage-format.js";

const plain = (text) => text.replace(/[  ]/g, " ");

test("Monat vor und zurück, auch über den Jahreswechsel", () => {
  assert.equal(shiftMonth("2026-03", -1), "2026-02");
  assert.equal(shiftMonth("2026-01", -1), "2025-12");
  assert.equal(shiftMonth("2025-12", 1), "2026-01");
  assert.equal(shiftMonth("kaputt", 1), "kaputt");
});

test("Monatsname deutsch", () => {
  assert.equal(monthLabel("2026-03"), "März 2026");
  assert.equal(monthLabel("2026-12"), "Dezember 2026");
  assert.equal(monthLabel("2026-13"), "–");
  assert.equal(monthLabel(null), "–");
});

test("nach dem aktuellen Monat gibt es keinen weiteren", () => {
  assert.equal(hasNextMonth("2026-02", "2026-03"), true);
  assert.equal(hasNextMonth("2026-03", "2026-03"), false);
  assert.equal(hasNextMonth("2025-12", "2026-01"), true);
  assert.equal(hasNextMonth(undefined, "2026-03"), false);
});

test("Dienste und Mengen mit Einheit", () => {
  assert.equal(serviceLabel("ELEVENLABS"), "ElevenLabs");
  assert.equal(serviceLabel("X_API"), "X (API)");
  assert.equal(plain(formatAmount(8200, "CREDITS")), "8.200 Credits");
  assert.equal(plain(formatAmount(2.5, "USD")), "2,50 $");
});

test("Balken: Stufe nach Schwelle und Limit, Breite begrenzt", () => {
  assert.equal(meterLevel({ used: 10, limit: 100, warningReached: false }), "ok");
  assert.equal(meterLevel({ used: 82, limit: 100, warningReached: true }), "warn");
  assert.equal(meterLevel({ used: 100, limit: 100, warningReached: true }), "full");
  assert.equal(meterLevel({ used: 0, limit: 0, warningReached: true }), "warn");
  assert.equal(meterWidth(150), 100);
  assert.equal(meterWidth(-3), 0);
  assert.equal(meterWidth(null), 0);
  assert.equal(plain(percentText(82.4)), "82 %");
  assert.equal(percentText(undefined), "–");
});

test("Warntext nach ui-contract und Wirkung nur im aktuellen Monat", () => {
  assert.equal(warningText({ service: "ELEVENLABS", percent: 82 }), "ElevenLabs: 82 % des Monatslimits verbraucht");
  assert.equal(warningAffects({ month: "2026-03", currentMonth: "2026-03" }, { service: "X_API", percent: 80 }), true);
  assert.equal(warningAffects({ month: "2026-02", currentMonth: "2026-03" }, { service: "X_API", percent: 80 }), false);
  assert.equal(warningAffects(null, { service: "X_API", percent: 80 }), false);
});
