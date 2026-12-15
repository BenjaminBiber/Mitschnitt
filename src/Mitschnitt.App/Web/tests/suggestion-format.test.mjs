import { test } from "node:test";
import assert from "node:assert/strict";

const {
  GENERAL_GROUP, accessInfo, addAllPayload, addManyPayload, addedMessage, groupSuggestions, initialPicks, suggestionKey,
  suggestionMeta, suggestionSummary, togglePick,
} = await import("../wwwroot/js/suggestion-format.js");

const items = [
  { type: "HN_STORIES", value: "100", label: "HN", tiles: [], access: "free", checked: true, isShowcaseSource: false, exists: true },
  { type: "REDDIT", value: "LocalLLaMA", label: "r/LocalLLaMA", tiles: ["Lokale Modelle"], access: "free", checked: true, isShowcaseSource: false, exists: false },
  { type: "FEED", value: "https://paid.example/feed", label: "Bezahlt", tiles: ["Neue Modelle", "Lokale Modelle"], access: "paid", checked: false, isShowcaseSource: false, exists: false },
  { type: "PAGE_WATCH", value: "https://www.profi.de/", label: "profi", tiles: ["Neue Modelle"], access: "partial", checked: false, isShowcaseSource: true, exists: false },
];

test("Schlüssel ohne Groß-/Kleinschreibung", () => {
  assert.equal(suggestionKey({ type: "REDDIT", value: " LocalLLaMA " }), suggestionKey({ type: "REDDIT", value: "localllama" }));
  assert.notEqual(suggestionKey({ type: "REDDIT", value: "a" }), suggestionKey({ type: "X_ACCOUNT", value: "a" }));
});

test("Gruppen je erster Kachel, allgemeine Quellen zuletzt", () => {
  const groups = groupSuggestions(items);
  assert.deepEqual(groups.map((g) => [g.title, g.items.map((i) => i.label)]), [
    ["Lokale Modelle", ["r/LocalLLaMA"]], ["Neue Modelle", ["Bezahlt", "profi"]], [GENERAL_GROUP, ["HN"]],
  ]);
  assert.deepEqual(groupSuggestions(null), []);
});

test("Zugang und Kurzzeile", () => {
  assert.deepEqual(accessInfo("paid"), { label: "kostenpflichtig", kind: "accent" });
  assert.equal(accessInfo("partial").label, "teilweise Bezahlschranke");
  assert.equal(accessInfo("unbekannt").label, "frei");
  assert.equal(suggestionMeta(items[3]), "Beobachtete Seiten · teilweise Bezahlschranke · ungeprüft");
  assert.equal(suggestionMeta(items[1]), "Reddit · frei");
});

test("Vorauswahl: fehlende ohne kostenpflichtige und ohne fehlgeschlagene Prüfung", () => {
  const picks = initialPicks([...items, { type: "FEED", value: "https://down.example/", access: "free", exists: false, probe: { ok: false } }]);
  assert.deepEqual(picks, [suggestionKey(items[1]), suggestionKey(items[3])]);
  assert.deepEqual(initialPicks(null), []);
});

test("Auswahl umschalten und Nutzdaten für sources.addMany", () => {
  let picks = togglePick([], suggestionKey(items[2]), true);
  picks = togglePick(picks, suggestionKey(items[0]), true);
  picks = togglePick(picks, suggestionKey(items[0]), false);
  picks = togglePick(picks, suggestionKey(items[0]), true);
  assert.deepEqual(addManyPayload(items, picks), { items: [{ type: "FEED", value: "https://paid.example/feed", label: "Bezahlt", isShowcaseSource: false, channelIds: [] }] },
    "vorhandene Quellen gehen nie mit");
  assert.deepEqual(addAllPayload(items).items.map((i) => i.label), ["r/LocalLLaMA", "Bezahlt", "profi"]);
  assert.deepEqual(addManyPayload(null, picks), { items: [] });
});

test("Zusammenfassung und Meldung nach dem Übernehmen", () => {
  assert.equal(suggestionSummary(items), "4 Vorschläge, davon 1 schon eingetragen");
  assert.equal(suggestionSummary([items[1]]), "1 Vorschlag");
  assert.equal(addedMessage({ added: 2, skipped: 1 }), "2 Quellen hinzugefügt – 1 war schon eingetragen.");
  assert.equal(addedMessage({ added: 1, skipped: 0 }), "1 Quelle hinzugefügt.");
  assert.equal(addedMessage({ added: 0, skipped: 3 }), "Keine neue Quelle hinzugefügt – 3 waren schon eingetragen.");
});
