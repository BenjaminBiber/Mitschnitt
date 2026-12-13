import { test } from "node:test";
import assert from "node:assert/strict";
import {
  selectionLabel, splitInterests, weightLabel, withInterest, withoutInterest,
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
