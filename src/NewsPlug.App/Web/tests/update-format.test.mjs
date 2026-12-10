import { test } from "node:test";
import assert from "node:assert/strict";
import { describeUpdate, releaseNoteLines } from "../wwwroot/js/update-format.js";

const base = { currentVersion: "0.1.0", availableVersion: null, notes: null, progress: 0, error: null, checkedAt: null };

test("Update: ohne Installer ist Suchen gesperrt", () => {
  const view = describeUpdate({ ...base, status: "NotInstalled" });
  assert.equal(view.canCheck, false);
  assert.equal(view.canInstall, false);
  assert.match(view.title, /nur in der installierten Version/);
});

test("Update: Noch nicht geprüft erlaubt die Suche", () => {
  const view = describeUpdate({ ...base, status: "Idle" });
  assert.equal(view.canCheck, true);
  assert.equal(view.busy, false);
});

test("Update: während der Suche ist alles gesperrt", () => {
  const view = describeUpdate({ ...base, status: "Checking" });
  assert.deepEqual([view.canCheck, view.canInstall, view.busy], [false, false, true]);
});

test("Update: aktuell zeigt den Zeitpunkt der Prüfung", () => {
  const view = describeUpdate({ ...base, status: "UpToDate", checkedAt: "2026-12-10T08:00:00+00:00" });
  assert.match(view.title, /neuesten Stand/);
  assert.match(view.detail, /^Zuletzt geprüft: /);
  assert.equal(view.canInstall, false);
});

test("Update: gefundene Version lässt sich installieren", () => {
  const view = describeUpdate({ ...base, status: "Available", availableVersion: "0.2.0" });
  assert.match(view.title, /Version 0\.2\.0 ist verfügbar/);
  assert.deepEqual([view.canCheck, view.canInstall], [true, true]);
});

test("Update: Download zeigt Fortschritt und sperrt die Knöpfe", () => {
  const view = describeUpdate({ ...base, status: "Downloading", availableVersion: "0.2.0", progress: 42 });
  assert.equal(view.progress, 42);
  assert.match(view.detail, /^42 %/);
  assert.deepEqual([view.canCheck, view.canInstall, view.busy], [false, false, true]);
});

test("Update: Fehler zeigt die Meldung und erlaubt erneutes Suchen", () => {
  const view = describeUpdate({ ...base, status: "Error", error: "Die Suche nach Updates ist fehlgeschlagen: offline" });
  assert.equal(view.kind, "warn");
  assert.match(view.title, /offline/);
  assert.deepEqual([view.canCheck, view.canInstall], [true, false]);
  assert.equal(describeUpdate({ ...base, status: "Error", error: "x", availableVersion: "0.2.0" }).canInstall, true);
});

test("Update: unbekannter Status fällt auf „noch nicht geprüft“ zurück", () => {
  assert.match(describeUpdate({ ...base, status: "Neu" }).title, /Noch nicht/);
});

test("Release-Hinweise: Markdown-Zeichen am Zeilenanfang fallen weg, Leerzeilen auch", () => {
  assert.deepEqual(releaseNoteLines("## Neu\n\n- Auto-Update\r\n* Fehler behoben\n"), ["Neu", "Auto-Update", "Fehler behoben"]);
  assert.deepEqual(releaseNoteLines(null), []);
});
