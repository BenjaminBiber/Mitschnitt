import { test } from "node:test";
import assert from "node:assert/strict";
import { installFakeDom } from "./fake-dom.mjs";

installFakeDom();
const { digestView } = await import("../wwwroot/js/views/digest.js");
const { channelCount, channelHint, digestActivity, digestFacts, itemDate, itemSources, refreshButton, withItemRating, withItemTipped } =
  await import("../wwwroot/js/digest-format.js");

const options = { now: new Date("2026-12-15T09:00:00Z"), timeZone: "Europe/Berlin" };
const item = (id, patch = {}) => ({
  candidateId: id, title: `Meldung ${id}`, sentence: "Ein Satz.", url: `https://a.example/${id}`, date: "2026-12-14T08:00:00Z", dated: true,
  sources: [{ label: "A", url: "https://a.example/1" }], providerCount: 1, isUpdate: false, episodeId: null, episodeTitle: null, rating: null, ratingReason: null, tipped: false, ...patch,
});
const channel = (id, items = [], patch = {}) => ({ id, name: `Kanal ${id}`, active: true, unsupplied: false, total: items.length, items, ...patch });
const data = (channels, patch = {}) => ({ enabled: true, updatedAt: "2026-12-15T04:03:00Z", nextRunAt: "2026-12-16T04:00:00Z", pending: 0, channels, ...patch });

const calls = [];
const ctx = { actions: new Proxy({}, { get: (_, name) => (...args) => calls.push([name, ...args]) }) };
const draw = (d, activity = "idle") => digestView.render({ digest: { status: "ready", data: d, error: null }, digestActivity: activity }, ctx);
const all = (node, tag) => node.querySelectorAll(tag);

test("Fakten im Kopf und Knopf je nach laufendem Lauf", () => {
  assert.deepEqual(digestFacts(data([], { pending: 12 }), options), ["Aktualisiert heute 05:03", "Nächstes Mal Mi. 16.12., 05:00", "12 Meldungen warten auf Einordnung"]);
  assert.deepEqual(digestFacts(data([], { updatedAt: null, enabled: false, pending: 1 }), options), ["Noch nie aktualisiert", "Nach Zeitplan abgeschaltet", "1 Meldung wartet auf Einordnung"]);
  assert.equal(digestActivity({ activeRun: null }), "idle");
  assert.equal(digestActivity({ activeRun: { kind: "OVERVIEW" } }), "overview");
  assert.equal(digestActivity({ activeRun: { kind: "PODCAST" } }), "podcast");
  assert.equal(digestActivity(null, true), "starting");
  assert.deepEqual(["idle", "starting", "overview", "podcast"].map((a) => refreshButton(a).disabled), [false, true, true, true]);
});

test("Datum, Quellen, Zählung und Hinweise", () => {
  assert.equal(itemDate(item(1), options), "Mo., 14.12.2026");
  assert.equal(itemDate(item(1, { dated: false }), options), "ohne Datum, gesehen Mo., 14.12.2026");
  assert.deepEqual(itemSources({ sources: [{ label: "x", url: "javascript:alert(1)" }, { label: "A", url: "https://a.example" }] }).map((s) => s.label), ["A"]);
  assert.equal(channelCount(channel(1, [item(1)])), "1 Meldung");
  assert.equal(channelCount(channel(1, [item(1)], { total: 24 })), "1 von 24 Meldungen");
  assert.match(channelHint(channel(1, [], { active: false })).text, /pausiert/);
  assert.match(channelHint(channel(1, [], { unsupplied: true })).text, /unversorgt/);
  assert.match(channelHint(channel(1)).text, /Nichts Neues/);
  assert.equal(channelHint(channel(1, [item(1)])), null);
});

test("Bewertung und Vormerkung gelten in jedem Kanal der Meldung", () => {
  const before = data([channel(1, [item(1), item(2)]), channel(2, [item(1)])]);
  const rated = withItemRating(before, 1, "DOWN", "Werbung");
  assert.deepEqual(rated.channels.flatMap((c) => c.items.map((i) => i.ratingReason)), ["Werbung", null, "Werbung"]);
  assert.equal(before.channels[0].items[0].rating, null);
  assert.deepEqual(withItemTipped(before, 2).channels[0].items.map((i) => i.tipped), [false, true]);
});

test("Meldung zeigt Link, Satz, Quellen, Folge; Daumen und Vormerken rufen die Aktionen", () => {
  calls.length = 0;
  const node = draw(data([channel(7, [item(1, { providerCount: 3, episodeId: 9, episodeTitle: "KI-Woche" }), item(2, { sentence: null, rating: "DOWN", tipped: true })])]));
  const hrefs = all(node, "a").map((a) => a.attributes.href);
  assert.ok(hrefs.includes("https://a.example/1") && hrefs.includes("#/episodes/9"));
  assert.match(node.textContent, /Ein Satz\..*In Folge „KI-Woche“.*3 unabhängige Quellen/);
  const buttons = all(node, "button");
  buttons.find((b) => b.attributes["aria-label"]?.startsWith("Gefällt mir –")).click();
  const tips = buttons.filter((b) => b.attributes["data-action"] === "tip-item");
  tips[0].click();
  assert.deepEqual(calls, [["rateItem", 1, 7, "UP"], ["tipItem", 1]]);
  assert.equal("disabled" in tips[1].attributes, true);
  assert.equal(all(node, "form").length, 1);
});

test("Sprungliste ab acht, zugeklappt ab zwanzig Kanälen", () => {
  const many = (n) => Array.from({ length: n }, (_, i) => channel(100 * n + i));
  assert.equal(all(draw(data(many(7))), "nav").length, 0);
  const eight = draw(data(many(8)));
  assert.equal(all(eight, "nav").length, 1);
  assert.ok(all(eight, "details").every((d) => "open" in d.attributes));
  assert.ok(all(draw(data(many(20))), "details").every((d) => !("open" in d.attributes)));
});

test("Ohne aktiven Kanal führt der Überblick zu den Themen", () => {
  assert.match(draw(data([])).textContent, /Noch kein Themenkanal angelegt/);
  const paused = draw(data([channel(1, [], { active: false })]));
  assert.match(paused.textContent, /Alle Themenkanäle sind pausiert/);
  assert.ok(all(paused, "a").some((a) => a.attributes.href === "#/interests"));
});
