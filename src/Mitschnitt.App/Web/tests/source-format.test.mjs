import { test } from "node:test";
import assert from "node:assert/strict";
import {
  SOURCE_TYPES, fetchPathLabel, groupSources, runSourceName, sourceMark, sourceName, sourceStatus, validateSource, withSource, withoutSource, privateFeedLabel, validatePrivateFeed } from "../wwwroot/js/source-format.js";

const source = (patch) => ({
  id: 1, type: "FEED", value: "https://a.example/feed", label: null, isShowcaseSource: false, enabled: true,
  lastFetchedAt: null, lastError: null, fetchPath: "DIRECT", lastFetchPath: null, ...patch,
});

test("Alle Typen aus data-model.md in fester Reihenfolge", () => {
  assert.deepEqual(SOURCE_TYPES.map((t) => t.type),
    ["HN_STORIES", "HN_SHOW", "GITHUB_SEARCH", "YOUTUBE_CHANNEL", "FEED", "PAGE_WATCH", "REDDIT", "X_ACCOUNT", "X_SEARCH"]);
});

test("Gruppierung nach Typ, leere Typen fehlen, innerhalb nach Name", () => {
  const groups = groupSources([
    source({ id: 1, type: "X_ACCOUNT", value: "simonw" }),
    source({ id: 2, type: "REDDIT", value: "LocalLLaMA" }),
    source({ id: 3, type: "REDDIT", value: "ClaudeAI" }),
    source({ id: 4, type: "NEU", value: "x" }),
  ]);
  assert.deepEqual(groups.map((g) => g.type), ["REDDIT", "X_ACCOUNT", "NEU"]);
  assert.equal(groups[0].label, "Reddit");
  assert.deepEqual(groups[0].items.map((s) => s.id), [3, 2]);
  assert.deepEqual(groupSources(null), []);
});

test("Anzeigename mit Präfix je Typ, Label hat Vorrang", () => {
  assert.equal(sourceName(source({ type: "REDDIT", value: "ClaudeAI" })), "r/ClaudeAI");
  assert.equal(sourceName(source({ type: "X_ACCOUNT", value: "simonw" })), "@simonw");
  assert.equal(sourceName(source({ type: "HN_STORIES", value: "100" })), "ab 100 Punkten");
  assert.equal(sourceName(source({ label: "OpenAI News" })), "OpenAI News");
});

test("Abrufweg: üblicher Weg, abweichender letzter Weg wird genannt", () => {
  assert.equal(fetchPathLabel(source({})), "direkt");
  assert.equal(fetchPathLabel(source({ type: "X_ACCOUNT", fetchPath: "WEB_SEARCH", lastFetchPath: "WEB_SEARCH" })), "Websuche");
  assert.equal(fetchPathLabel(source({ type: "X_ACCOUNT", fetchPath: "WEB_SEARCH", lastFetchPath: "X_API" })), "X-API (zuletzt), sonst Websuche");
});

test("Status: aus, Fehler, nie abgerufen, abgerufen", () => {
  assert.equal(sourceStatus(source({ enabled: false, lastError: "x" })).kind, "off");
  assert.equal(sourceStatus(source({ lastError: "Zeitüberschreitung" })).kind, "error");
  assert.equal(sourceStatus(source({})).kind, "never");
  assert.equal(sourceStatus(source({ lastFetchedAt: "2026-12-08T05:00:00Z" })).kind, "ok");
});

test("Prüfung je Typ", () => {
  const ok = [
    ["HN_STORIES", "100"], ["HN_SHOW", " 30 "], ["GITHUB_SEARCH", "topic:mcp"], ["YOUTUBE_CHANNEL", "UCXZCJLdBC09xxGZ6gcdrc6A"],
    ["YOUTUBE_CHANNEL", "https://www.youtube.com/channel/UCXZCJLdBC09xxGZ6gcdrc6A"], ["FEED", "https://a.example/feed"],
    ["PAGE_WATCH", "http://a.example/news"], ["REDDIT", "r/LocalLLaMA"], ["X_ACCOUNT", "@AnthropicAI"], ["X_SEARCH", "\"built with claude\""],
  ];
  for (const [type, value] of ok) assert.equal(validateSource(type, value), null, `${type} ${value}`);

  const bad = [
    ["HN_STORIES", "viele"], ["HN_SHOW", "-1"], ["HN_SHOW", "100001"], ["YOUTUBE_CHANNEL", "@kanal"], ["FEED", "a.example/feed"],
    ["PAGE_WATCH", "javascript:alert(1)"], ["REDDIT", "r/a"], ["X_ACCOUNT", "@viel_zu_langer_name"], ["X_SEARCH", "a".repeat(257)],
    ["GITHUB_SEARCH", "  "], ["RSS", "https://a.example/"],
  ];
  for (const [type, value] of bad) assert.equal(typeof validateSource(type, value), "string", `${type} ${value}`);
});

test("Liste nach Änderung und Löschung", () => {
  const data = { items: [source({ id: 1 }), source({ id: 2 })] };
  assert.equal(withSource(data, source({ id: 2, enabled: false })).items[1].enabled, false);
  assert.deepEqual(withSource(data, source({ id: 3 })).items.map((s) => s.id), [1, 2, 3]);
  assert.deepEqual(withoutSource(data, 1).items.map((s) => s.id), [2]);
  assert.deepEqual(withSource(null, source({ id: 5 })).items.map((s) => s.id), [5]);
});

test("Jeder Typ hat ein Anbieter-Zeichen, unbekannte keins", () => {
  for (const { type } of SOURCE_TYPES) assert.match(sourceMark(type), /^i-src-/);
  assert.equal(sourceMark("HN_STORIES"), sourceMark("HN_SHOW"));
  assert.equal(sourceMark("X_ACCOUNT"), "i-src-x");
  assert.equal(sourceMark("GOPHER"), null);
});

test("Name in der Lauf-Ansicht unterscheidet Hacker News und Show HN", () => {
  assert.equal(runSourceName(source({ type: "HN_STORIES", value: "100" })), "Hacker News ab 100 Punkten");
  assert.equal(runSourceName(source({ type: "HN_SHOW", value: "30" })), "Show HN ab 30 Punkten");
  assert.equal(runSourceName(source({ type: "HN_SHOW", value: "30", label: "Show HN klein" })), "Show HN klein");
  assert.equal(runSourceName(source({ type: "REDDIT", value: "LocalLLaMA" })), "r/LocalLLaMA");
  assert.equal(runSourceName(source({ label: "Anthropic News" })), "Anthropic News");
});

test("Privater Feed: Anzeige ohne Adresse und Prüfung der Eingaben", () => {
  assert.equal(privateFeedLabel({ isPrivate: true, host: "beispiel.substack.com" }), "Privater Feed · beispiel.substack.com");
  assert.equal(privateFeedLabel({ isPrivate: true, host: null }), "Privater Feed");
  assert.equal(validatePrivateFeed("https://a.example/feed?token=x", "Abo"), null);
  assert.match(validatePrivateFeed("", "Abo"), /Feed-Adresse/);
  assert.match(validatePrivateFeed("kein link", "Abo"), /http/);
  assert.match(validatePrivateFeed("https://a.example/feed", " "), /Anzeigenamen/);
  assert.equal(validatePrivateFeed("https://a.example/feed", "", { requireLabel: false }), null);
  assert.match(validatePrivateFeed(`https://a.example/${"x".repeat(2100)}`, "Abo"), /höchstens 2048/);
});
