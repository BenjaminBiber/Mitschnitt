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

test("Verbrauch je Laufart mit Kosten je Lauf; mit nur einer Art keine Tabelle", async () => {
  const { kindRows } = await import("../wwwroot/js/usage-format.js");
  const rows = kindRows([{ kind: "PODCAST", runs: 2, reportedCostUsd: 5 }, { kind: "OVERVIEW", runs: 10, reportedCostUsd: 1 }, { kind: null, runs: 0, reportedCostUsd: 2 }]);
  assert.deepEqual(rows.map((r) => [r.label, r.costPerRun]), [["Podcast", 2.5], ["Überblick", 0.1], ["Außerhalb eines Laufs", null]]);
  assert.deepEqual(kindRows([{ kind: "PODCAST", runs: 2, reportedCostUsd: 5 }]), []);
  assert.deepEqual(kindRows(undefined), []);
});

test("Säulen „Kosten je Lauf“: ältester zuerst, Aufrufe außerhalb am Ende, Zustand als Füllung", async () => {
  const { costColumns } = await import("../wwwroot/js/usage-format.js");
  const runs = [
    { runId: 9, status: "FAILED", startedAt: "2026-03-09T05:00:00Z", calls: 2, reportedCostUsd: 0.5 },
    { runId: null, status: null, startedAt: null, calls: 1, reportedCostUsd: null },
    { runId: 7, status: "SUCCEEDED", startedAt: "2026-03-05T05:00:00Z", calls: 4, reportedCostUsd: 2 },
    { runId: 8, status: "NOTHING", startedAt: "2026-03-07T05:00:00Z", calls: 1, reportedCostUsd: 0.2 },
  ];
  const columns = costColumns(runs);
  assert.deepEqual(columns.map((c) => [c.runId, c.kind, c.share]), [[7, "ok", 1], [8, "nothing", 0.1], [9, "failed", 0.25], [null, "ok", 0]]);
  assert.deepEqual(costColumns([{ runId: 1, status: "SUCCEEDED", startedAt: "2026-03-05T05:00:00Z", calls: 1, reportedCostUsd: null }]), []);
  assert.deepEqual(costColumns(null), []);
});

test("Balken „Kosten je Schritt“: über alle Läufe summiert, größter Posten zuerst, Anteile gerundet", async () => {
  const { costByStep } = await import("../wwwroot/js/usage-format.js");
  const runs = [
    { steps: [{ step: "ANALYZE", reportedCostUsd: 1.5 }, { step: "SCRIPT", reportedCostUsd: 0.5 }, { step: "PREFILTER", reportedCostUsd: null }] },
    { steps: [{ step: "ANALYZE", reportedCostUsd: 1.5 }, { step: "SCRIPT", reportedCostUsd: 0.5 }] },
  ];
  assert.deepEqual(costByStep(runs), [{ step: "ANALYZE", cost: 3, share: 1, percent: 75 }, { step: "SCRIPT", cost: 1, share: 1 / 3, percent: 25 }]);
  assert.deepEqual(costByStep([{ steps: [{ step: "ANALYZE", reportedCostUsd: null }] }]), []);
});
