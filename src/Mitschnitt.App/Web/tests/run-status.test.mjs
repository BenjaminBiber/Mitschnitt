import { test } from "node:test";
import assert from "node:assert/strict";
import { applyFinished, applyProgress, canRetryRun, canStartRun, headerStatus, progressText, runStatusLabel, stepLabel } from "../wwwroot/js/run-status.js";

const plain = (text) => text.replace(/[  ]/g, " ");
const tz = { timeZone: "Europe/Berlin" };
const base = { enabled: true, onboardingCompleted: true, nextRunAt: null, activeRun: null, lastRun: null, latestEpisode: null };

test("Schritt und Teilfortschritt wie im Tray-Tooltip", () => {
  assert.equal(progressText({ step: "ANALYZE", item: "3/6" }), "Analysiere 3/6");
  assert.equal(progressText({ step: "SCRIPT" }), "Schreibe Skript");
  assert.equal(progressText({ step: null }), "Lauf startet");
  assert.equal(stepLabel("UNBEKANNT"), "UNBEKANNT");
  assert.equal(runStatusLabel("PARTIAL"), "mit Hinweisen");
});

test("Kopfzeile zeigt den nächsten Termin", () => {
  const view = headerStatus({ ...base, nextRunAt: "2026-12-15T05:00:00Z" }, tz);
  assert.equal(view.kind, "idle");
  assert.equal(plain(view.text), "Nächste Folge Di., 15.12.2026, 06:00");
  assert.equal(headerStatus(base).text, "Kein Termin geplant");
});

test("Kopfzeile zeigt aktiven Schritt mit Fortschritt und Lauf", () => {
  const view = headerStatus({ ...base, activeRun: { runId: 7, status: "RUNNING", step: "ANALYZE", item: "3/6" } });
  assert.deepEqual(view, { kind: "running", text: "Lauf: Analysiere 3/6", runId: 7 });
});

test("Kopfzeile zeigt Pause mit Grund", () => {
  const view = headerStatus({ ...base, activeRun: { runId: 7, status: "PAUSED", message: "Claude-Limit erreicht" } });
  assert.equal(view.kind, "paused");
  assert.equal(view.text, "Lauf pausiert: Claude-Limit erreicht");
});

test("Kopfzeile zeigt Fehlerhinweis des letzten Laufs vor dem Termin", () => {
  const view = headerStatus({ ...base, nextRunAt: "2026-12-15T05:00:00Z", lastRun: { id: 4, status: "BLOCKED", message: "Claude nicht angemeldet" } });
  assert.deepEqual(view, { kind: "error", text: "Letzter Lauf blockiert: Claude nicht angemeldet", runId: 4 });
});

test("Kopfzeile bei ausgeschaltetem Hauptschalter", () => {
  assert.equal(headerStatus({ ...base, enabled: false, lastRun: { id: 1, status: "SUCCEEDED" } }).kind, "off");
  assert.equal(headerStatus(null).text, "");
});

test("Start nur ohne aktiven Lauf und ohne laufenden Start", () => {
  assert.equal(canStartRun(base), true);
  assert.equal(canStartRun(base, true), false);
  assert.equal(canStartRun({ ...base, activeRun: { runId: 1, status: "PAUSED" } }), false);
  assert.equal(canStartRun({ ...base, onboardingCompleted: false }), false);
});

test("Erneut anstoßen bei Pause sofort, nach Abbruch oder Blockade nur ohne aktiven Lauf", () => {
  assert.equal(canRetryRun("PAUSED"), true);
  assert.equal(canRetryRun("FAILED"), true);
  assert.equal(canRetryRun("BLOCKED", null), true);
  assert.equal(canRetryRun("FAILED", { runId: 2, status: "RUNNING" }), false);
  assert.equal(canRetryRun("FAILED", null, true), false);
  assert.equal(canRetryRun("SUCCEEDED"), false);
  assert.equal(canRetryRun("RUNNING"), false);
  assert.equal(canRetryRun(undefined), false);
});

test("run.progress setzt den aktiven Lauf und behält den Schritt bei einer Pause", () => {
  let status = applyProgress(base, { runId: 3, status: "RUNNING", step: "ANALYZE", item: "1/6", stepStatus: "RUNNING" });
  assert.deepEqual(status.activeRun, { runId: 3, kind: "PODCAST", status: "RUNNING", step: "ANALYZE", item: "1/6", stepStatus: "RUNNING", message: null });
  status = applyProgress(status, { runId: 3, status: "PAUSED", step: null, message: "Kein Netz" });
  assert.equal(status.activeRun.step, "ANALYZE");
  assert.equal(status.activeRun.item, "1/6");
  assert.equal(status.activeRun.message, "Kein Netz");
  status = applyProgress(status, { runId: 3, status: "RUNNING", step: "SCRIPT" });
  assert.equal(status.activeRun.item, null);
  assert.equal(applyProgress(base, { status: "RUNNING" }), base);
});

test("Überblicks-Lauf: eigener Text, letzter Podcast-Lauf bleibt, Fehler steht in der Kopfzeile", () => {
  const before = { ...base, lastRun: { id: 2, status: "SUCCEEDED" }, overview: { enabled: true, pending: 4 } };
  let status = applyProgress(before, { runId: 3, kind: "OVERVIEW", status: "RUNNING", step: "COLLECT_DIRECT", item: "2/9" });
  assert.equal(headerStatus(status).text, "Überblick: Sammle Quellen 2/9");
  status = applyFinished(status, { runId: 3, kind: "OVERVIEW", status: "FAILED", message: "Kein Netz" });
  assert.equal(status.activeRun, null);
  assert.equal(status.lastRun.id, 2);
  assert.deepEqual([status.overview.pending, status.overview.lastRun.status], [4, "FAILED"]);
  assert.deepEqual(headerStatus(status), { kind: "error", text: "Überblick nicht aktualisiert: Kein Netz", runId: 3 });
});

test("run.progress mit Endzustand wirkt wie run.finished", () => {
  const status = applyProgress({ ...base, activeRun: { runId: 3, status: "RUNNING" } }, { runId: 3, status: "FAILED", message: "kaputt" });
  assert.equal(status.activeRun, null);
  assert.equal(status.lastRun.status, "FAILED");
});

test("run.finished beendet den aktiven Lauf und merkt Folge und Hinweis", () => {
  const running = { ...base, activeRun: { runId: 3, status: "RUNNING" }, lastRun: { id: 3, status: "RUNNING", startedAt: "2026-12-10T05:00:00Z" } };
  const status = applyFinished(running, { runId: 3, status: "PARTIAL", episodeId: 9, message: null });
  assert.equal(status.activeRun, null);
  assert.deepEqual(status.lastRun, { id: 3, status: "PARTIAL", startedAt: "2026-12-10T05:00:00Z", episodeId: 9, message: null });
  const other = applyFinished({ ...base, activeRun: { runId: 5, status: "RUNNING" } }, { runId: 3, status: "FAILED" });
  assert.equal(other.activeRun.runId, 5);
});
