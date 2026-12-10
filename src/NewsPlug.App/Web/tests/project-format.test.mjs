import { test } from "node:test";
import assert from "node:assert/strict";
import { briefSections, briefStatusBadge, withProject, withoutProject } from "../wwwroot/js/project-format.js";

test("Zustand des Steckbriefs als Kennzeichen", () => {
  assert.deepEqual(briefStatusBadge("READY"), { label: "Steckbrief aktuell", kind: "accent" });
  assert.equal(briefStatusBadge("STALE").kind, "warn");
  assert.equal(briefStatusBadge("UNSINN").label, "Zustand unbekannt");
});

test("Steckbrief ohne Inhalt ist null, leere Baustellen fallen weg", () => {
  assert.equal(briefSections(null), null);
  assert.equal(briefSections({ purpose: " ", openIssues: [] }), null);
  assert.deepEqual(briefSections({ purpose: "Zweck", stack: 3, openIssues: ["A", "", 7] }),
    { purpose: "Zweck", stack: null, structure: null, openIssues: ["A"] });
});

test("Liste wird nach Name fortgeschrieben", () => {
  const list = { items: [{ id: 1, name: "Beta" }] };
  const added = withProject(list, { id: 2, name: "Alpha" });
  assert.deepEqual(added.items.map((p) => p.id), [2, 1]);
  assert.equal(withProject(added, { id: 1, name: "Beta", notes: "n" }).items[1].notes, "n");
  assert.deepEqual(withoutProject(added, 2).items.map((p) => p.id), [1]);
  assert.deepEqual(withProject(null, { id: 3, name: "C" }).items.map((p) => p.id), [3]);
});
