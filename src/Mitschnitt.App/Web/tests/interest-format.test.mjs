import { test } from "node:test";
import assert from "node:assert/strict";
import {
  deleteChannelMessage, groupByChannel, limitValue, priorityHint, selectionLabel, suggestLabel, weightLabel, withChannel, withInterest, withoutInterest,
} from "../wwwroot/js/interest-format.js";

const list = {
  items: [
    { id: 1, name: "MCP-Server", predefined: true, selected: true, weight: 1 },
    { id: 2, name: "Neue Modelle", predefined: true, selected: false, weight: 0.5 },
    { id: 3, name: "Barrierefreiheit", predefined: false, selected: true, weight: 1.15 },
  ],
};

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

const channelList = {
  channels: [
    { id: 1, name: "KI", priority: "NORMAL", suggestTotal: 21, suggestMissing: 0 },
    { id: 2, name: "Hof", priority: "NORMAL", suggestTotal: 6, suggestMissing: 6 },
    { id: 3, name: "Leer", priority: "LOW" },
  ],
  items: [
    { id: 1, name: "MCP-Server", predefined: true, selected: true, channelId: 1 },
    { id: 2, name: "Landtechnik", predefined: true, selected: false, channelId: 2 },
    { id: 3, name: "Milchwirtschaft", predefined: true, selected: true, channelId: 2 },
    { id: 5, name: "Kartoffelroder", predefined: false, selected: true, channelId: 2 },
  ],
};

test("groupByChannel: Kacheln und eigene Themen je Kanal mit Auswahlstand", () => {
  const groups = groupByChannel(channelList);
  assert.deepEqual(groups.map((g) => [g.id, g.name, g.tiles.map((t) => t.id), g.own.map((t) => t.id), g.selected]), [
    [1, "KI", [1], [], 1], [2, "Hof", [2, 3], [5], 2], [3, "Leer", [], [], 0],
  ]);
  assert.deepEqual(groupByChannel({ items: channelList.items }), []);
  assert.deepEqual(groupByChannel(null), []);
});

test("suggestLabel nennt den Stand der Quellenvorschläge", () => {
  assert.equal(suggestLabel({ suggestTotal: 6, suggestMissing: 6 }), "Alle Vorschläge für meine Themen übernehmen (6)");
  assert.equal(suggestLabel({ suggestTotal: 6, suggestMissing: 2 }), "Fehlende Vorschläge übernehmen (2 neu)");
  assert.equal(suggestLabel({ suggestTotal: 6, suggestMissing: 0 }), "Vorschläge übernommen");
  assert.equal(suggestLabel({ suggestTotal: 0, suggestMissing: 0 }), null);
});

test("withChannel ersetzt oder ergänzt, priorityHint erklärt die Stufe, limitValue kennt leer", () => {
  const next = withChannel(channelList, { ...channelList.channels[1], priority: "HIGH" });
  assert.deepEqual(next.channels.map((c) => c.priority), ["NORMAL", "HIGH", "LOW"]);
  assert.equal(channelList.channels[1].priority, "NORMAL");
  assert.equal(withChannel(channelList, { id: 9, name: "Neu" }).channels.length, 4);
  assert.match(priorityHint("HIGH"), /zwei/);
  assert.match(priorityHint("LOW"), /× 0,7/);
  assert.match(priorityHint(undefined), /Normal/);
  assert.deepEqual([limitValue(""), limitValue("  "), limitValue("0"), limitValue(" 12 "), limitValue(undefined)], [null, null, 0, 12, null]);
});

test("Löschfrage nennt Quellen, die nur diesem Kanal gehören", () => {
  assert.match(deleteChannelMessage({ name: "Hof", soleSourceCount: 0 }), /„Hof“.*Quellen bleiben erhalten.*Folgen bleiben/);
  assert.match(deleteChannelMessage({ name: "Hof", soleSourceCount: 1 }), /Eine Quelle.*für alle Kanäle/);
  assert.match(deleteChannelMessage({ name: "Hof", soleSourceCount: 3 }), /3 Quellen.*für alle Kanäle/);
});
