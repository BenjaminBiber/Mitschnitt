import { test } from "node:test";
import assert from "node:assert/strict";
import {
  areaName, groupByArea, priorityHint, selectionLabel, splitInterests, suggestLabel, weightLabel, withAreaPriority, withInterest, withoutInterest,
} from "../wwwroot/js/interest-format.js";

const list = {
  items: [
    { id: 1, name: "MCP-Server", predefined: true, selected: true, weight: 1 },
    { id: 2, name: "Neue Modelle", predefined: true, selected: false, weight: 0.5 },
    { id: 3, name: "Barrierefreiheit", predefined: false, selected: true, weight: 1.15 },
  ],
};

test("Kacheln und eigene Themen getrennt", () => {
  const { tiles, own } = splitInterests(list);
  assert.deepEqual(tiles.map((t) => t.id), [1, 2]);
  assert.deepEqual(own.map((t) => t.id), [3]);
  assert.deepEqual(splitInterests(null), { tiles: [], own: [] });
});

test("Auswahl zählen", () => {
  assert.equal(selectionLabel(list), "2 von 3 ausgewählt");
  assert.equal(selectionLabel(null), "0 von 0 ausgewählt");
});

test("Gewicht mit Komma und mindestens einer Nachkommastelle", () => {
  assert.equal(weightLabel(1), "1,0");
  assert.equal(weightLabel(1.15), "1,15");
  assert.equal(weightLabel(0.2), "0,2");
  assert.equal(weightLabel(1.4), "1,4");
  assert.equal(weightLabel(1.1500000001), "1,15");
  assert.equal(weightLabel(null), "0,0");
  assert.equal(weightLabel(undefined), "–");
  assert.equal(weightLabel("x"), "–");
});

test("Liste nach Änderung fortschreiben", () => {
  const changed = withInterest(list, { id: 2, name: "Neue Modelle", predefined: true, selected: true, weight: 0.5 });
  assert.equal(changed.items.find((i) => i.id === 2).selected, true);
  assert.equal(changed.items.length, 3);
  assert.equal(list.items.find((i) => i.id === 2).selected, false);

  const added = withInterest(list, { id: 9, name: "Neu", predefined: false, selected: true, weight: 1 });
  assert.deepEqual(added.items.map((i) => i.id), [1, 2, 3, 9]);
  assert.deepEqual(withInterest(null, { id: 9 }).items.map((i) => i.id), [9]);
});

test("Thema aus der Liste entfernen", () => {
  assert.deepEqual(withoutInterest(list, 3).items.map((i) => i.id), [1, 2]);
  assert.equal(withoutInterest(null, 3), null);
});

const areaList = {
  areas: [
    { key: "ki", name: "KI", description: "Modelle", suggestTotal: 21, suggestMissing: 0 },
    { key: "agrar", name: "Landwirtschaft", description: "Hof", suggestTotal: 6, suggestMissing: 6 },
  ],
  items: [
    { id: 1, name: "MCP-Server", predefined: true, selected: true, area: "ki" },
    { id: 2, name: "Landtechnik", predefined: true, selected: false, area: "agrar" },
    { id: 3, name: "Milchwirtschaft", predefined: true, selected: true, area: "agrar" },
    { id: 4, name: "Alt", predefined: true, selected: true, area: null },
    { id: 5, name: "Kartoffelroder", predefined: false, selected: true, area: "agrar" },
  ],
};

test("groupByArea: Kacheln je Bereich mit Auswahlstand, Unbekanntes am Ende, ohne Bereiche leer", () => {
  const groups = groupByArea(areaList);
  assert.deepEqual(groups.map((g) => [g.key, g.name, g.tiles.map((t) => t.id), g.selected]), [
    ["ki", "KI", [1], 1], ["agrar", "Landwirtschaft", [2, 3], 1], [null, "Weitere", [4], 1],
  ]);
  assert.equal(groups[1].suggestMissing, 6);
  assert.deepEqual(groupByArea({ items: areaList.items }), []);
  assert.deepEqual(groupByArea(null), []);
});

test("areaName und suggestLabel", () => {
  assert.equal(areaName(areaList, "agrar"), "Landwirtschaft");
  assert.equal(areaName(areaList, "sport"), null);
  assert.equal(areaName(null, "ki"), null);
  assert.equal(suggestLabel({ suggestTotal: 6, suggestMissing: 6 }), "Alle Vorschläge für meine Themen übernehmen (6)");
  assert.equal(suggestLabel({ suggestTotal: 6, suggestMissing: 2 }), "Fehlende Vorschläge übernehmen (2 neu)");
  assert.equal(suggestLabel({ suggestTotal: 6, suggestMissing: 0 }), "Vorschläge übernommen");
  assert.equal(suggestLabel({ suggestTotal: 0, suggestMissing: 0 }), null);
});

test("withAreaPriority setzt die Wichtigkeit eines Bereichs, priorityHint erklärt die Stufe", () => {
  const list = { items: [], areas: [{ key: "ki", priority: "NORMAL" }, { key: "agrar", priority: "NORMAL" }] };
  const next = withAreaPriority(list, "agrar", "HIGH");
  assert.deepEqual(next.areas.map((a) => a.priority), ["NORMAL", "HIGH"]);
  assert.equal(list.areas[1].priority, "NORMAL");
  assert.equal(withAreaPriority(null, "ki", "LOW"), null);
  assert.match(priorityHint("HIGH"), /zwei feste Plätze/);
  assert.match(priorityHint("LOW"), /kein fester Platz/);
  assert.match(priorityHint(undefined), /ein fester Platz/);
});
