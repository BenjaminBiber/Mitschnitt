import { test } from "node:test";
import assert from "node:assert/strict";
import { installFakeDom } from "./fake-dom.mjs";

installFakeDom();
const { sourcesView } = await import("../wwwroot/js/views/sources.js");
const { assignmentHint, coverageFlags, coverageProblems, coverageSummary, lastSuccessText, sourceChannelLabel, toggleId } =
  await import("../wwwroot/js/coverage-format.js");

const row = (patch = {}) => ({ sourceId: 1, name: "A", type: "FEED", forAll: false, delivered: 40, aboveThreshold: 1, lastSuccessAt: "2026-12-14T05:00:00Z", lastError: null, flags: [], ...patch });
const channel = (id, rows = [], patch = {}) => ({ id, name: `Kanal ${id}`, active: true, unsupplied: false, rows, ...patch });
const source = (id, channelIds = []) => ({ id, type: "FEED", value: `https://a${id}.example/feed`, label: `Quelle ${id}`, enabled: true, isShowcaseSource: false, lastFetchedAt: null, lastError: null, fetchPath: "DIRECT", lastFetchPath: null, channelIds });
const options = { now: new Date("2026-12-15T09:00:00Z"), timeZone: "Europe/Berlin" };

test("Summen, Kennzeichen und letzter Erfolg", () => {
  const ch = channel(1, [row({ flags: ["NOISY"] }), row({ delivered: 3, aboveThreshold: 2, flags: ["OFF"] })]);
  assert.equal(coverageSummary(ch), "43 geliefert · 3 über der Schwelle");
  assert.equal(coverageProblems(ch), 1);
  assert.deepEqual(coverageFlags(row({ flags: ["ERROR", "SILENT", "UNBEKANNT"] })).map((f) => f.label), ["Fehler", "Still"]);
  assert.equal(lastSuccessText(row(), options), "gestern 06:00");
  assert.equal(lastSuccessText(row({ lastSuccessAt: null, lastError: "HTTP 500" }), options), "noch nie · HTTP 500");
});

test("Zuordnung: Beschriftung, Umschalten und Warnung vor Nebenwirkungen", () => {
  const channels = [channel(1), channel(2)];
  assert.equal(sourceChannelLabel(source(1), channels), "Für alle Kanäle");
  assert.equal(sourceChannelLabel(source(1, [2, 1]), channels), "Kanal 2, Kanal 1");
  assert.deepEqual(toggleId([3], 1, true, [1, 2, 3]), [1, 3]);
  assert.deepEqual(toggleId([1, 3], 1, false, [1, 2, 3]), [3]);
  const sources = [source(1), source(2, [1]), source(3, [1, 2])];
  assert.equal(assignmentHint(channels[0], sources, [2, 3]), null);
  assert.match(assignmentHint(channels[0], sources, [1, 2, 3]), /^1 Quelle gilt bisher für alle Kanäle und danach nur noch/);
  assert.match(assignmentHint(channels[0], sources, []), /^1 Quelle gilt danach für alle Kanäle/);
});

test("Quellen-Ansicht zeigt Abdeckung je Kanal und die Zuordnung an der Kachel", () => {
  const ready = (data) => ({ status: "ready", data, error: null });
  const coverage = { days: 7, channels: [
    channel(1, [row({ flags: ["NOISY"] }), row({ sourceId: null, name: "Suchauftrag", type: null })]),
    channel(2, [], { unsupplied: true, active: false }),
  ] };
  const node = sourcesView.render({ sources: ready({ items: [source(1, [1]), source(2)] }), coverage: ready(coverage) }, { actions: {} });
  const details = node.querySelectorAll("details");
  assert.equal(details.length, 2);
  assert.match(details[0].textContent, /Kanal 1.*80 geliefert · 2 über der Schwelle.*1 auffällige Quelle.*Viel Rauschen.*Suchauftrag/);
  assert.match(details[1].textContent, /Unversorgt.*Pausiert.*Für diesen Kanal liefert nichts.*Vorschläge ansehen/);
  const buttons = node.querySelectorAll("button").filter((b) => "data-source-channels" in b.attributes);
  assert.deepEqual(buttons.map((b) => b.textContent), ["interestsKanal 1", "interestsFür alle Kanäle"]);

  const without = sourcesView.render({ sources: ready({ items: [source(1)] }) }, { actions: {} });
  assert.equal(without.querySelectorAll("details").length, 0);
  assert.equal(without.querySelectorAll("button").some((b) => "data-source-channels" in b.attributes), false);
});
