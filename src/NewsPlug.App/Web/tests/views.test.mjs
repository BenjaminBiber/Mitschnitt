import { test } from "node:test";
import assert from "node:assert/strict";

// Minimales DOM, gerade genug für ui.el(): Ansichten lassen sich so ohne Browser zeichnen und prüfen.
class FakeNode {
  constructor() { this.childNodes = []; }
  append(...children) { for (const c of children) this.childNodes.push(typeof c === "string" ? new FakeText(c) : c); }
  replaceChildren(...children) { this.childNodes = []; this.append(...children); }
  get textContent() { return this.childNodes.map((c) => c.textContent).join(""); }
  set textContent(value) { this.childNodes = [new FakeText(String(value))]; }
  *descendants() { for (const c of this.childNodes) { yield c; if (c.descendants) yield* c.descendants(); } }
  querySelector(selector) { return this.querySelectorAll(selector)[0] ?? null; }
  querySelectorAll(selector) {
    const [, tag, attr, value] = selector.match(/^(\w*)(?:\[([\w-]+)=([\w-]+)\])?$/) ?? [];
    return [...this.descendants()].filter((n) => n instanceof FakeElement && (!tag || n.tagName === tag) && (!attr || n.attributes[attr] === value));
  }
}
class FakeText extends FakeNode {
  constructor(text) { super(); this.text = text; }
  get textContent() { return this.text; }
}
class FakeElement extends FakeNode {
  constructor(tag) { super(); this.tagName = tag; this.attributes = {}; this.listeners = {}; }
  setAttribute(name, value) { this.attributes[name] = value; }
  getAttribute(name) { return this.attributes[name] ?? null; }
  removeAttribute(name) { delete this.attributes[name]; }
  addEventListener(type, handler) { (this.listeners[type] ??= []).push(handler); }
  click() { for (const h of this.listeners.click ?? []) h(); }
}
globalThis.Node = FakeNode;
globalThis.document = { createElement: (tag) => new FakeElement(tag), createTextNode: (text) => new FakeText(text) };

const { overviewView } = await import("../wwwroot/js/views/overview.js");
const { episodesView } = await import("../wwwroot/js/views/episodes.js");
const { renderHeader } = await import("../wwwroot/js/views/header.js");
const { createPlayerCache } = await import("../wwwroot/js/player.js");
const { projectsView } = await import("../wwwroot/js/views/projects.js");

const ready = (data) => ({ status: "ready", data, error: null });
const episode = {
  id: 9, runId: 3, kind: "FULL", title: "KI-Woche", hook: "Was neu ist", createdAt: "2026-12-08T05:00:00Z", durationSeconds: 372,
  topicCount: 1, isNothing: false, usesFallbackVoice: true, audioUrl: "https://media.newsplug.invalid/2026/9.mp3",
};
const started = [];
const ctx = () => ({ players: createPlayerCache(), actions: { startRun: () => started.push(true), loadStatus() {}, openFolder() {}, deleteEpisode() {} } });
const links = (node) => node.querySelectorAll("a").map((a) => a.attributes.href);

test("Übersicht mit Kacheln und letzter Folge samt Player", () => {
  const status = { enabled: true, nextRunAt: null, activeRun: { runId: 3, status: "RUNNING", step: "ANALYZE", item: "2/6" },
    lastRun: { id: 3, status: "RUNNING", startedAt: "2026-12-08T05:00:00Z" }, latestEpisode: episode };
  const node = overviewView.render({ route: { tab: "overview", params: [] }, status: ready(status) }, ctx());
  assert.match(node.textContent, /Analysiere 2\/6/);
  assert.match(node.textContent, /KI-Woche/);
  assert.match(node.textContent, /Ersatzstimme/);
  assert.equal(node.querySelector("audio").attributes.src, "https://media.newsplug.invalid/2026/9.mp3");
  assert.ok(links(node).includes("#/episodes/9"));
});

test("Übersicht ohne Folge bietet „jetzt erzeugen“ an", () => {
  const status = { enabled: true, nextRunAt: null, activeRun: null, lastRun: null, latestEpisode: null };
  const node = overviewView.render({ route: { tab: "overview", params: [] }, status: ready(status) }, ctx());
  assert.match(node.textContent, /Noch keine Folge – jetzt erzeugen/);
  node.querySelector("button").click();
  assert.equal(started.length, 1);
});

test("Lauf-Detail mit Schritten, Hinweisen und Verbrauch", () => {
  const run = { id: 3, trigger: "MANUAL", status: "FAILED", startedAt: "2026-12-08T05:00:00Z", finishedAt: null, notes: ["ANALYZE: kaputt"],
    steps: [{ step: "ANALYZE", itemKey: "topic:1", status: "FAILED", attempts: 2, error: "kaputt" }],
    usage: [{ step: "ANALYZE", calls: 2, inputTokens: 1000, outputTokens: 200, webSearches: 3, reportedCostUsd: 0.42, durationMs: 65000 }], episodeId: null };
  const node = overviewView.render({ route: { tab: "overview", params: ["run", "3"] }, run: ready(run) }, ctx());
  assert.match(node.textContent, /Lauf 3 – abgebrochen/);
  assert.match(node.textContent, /Analysiere/);
  assert.match(node.textContent, /1 min 5 s/);
  assert.deepEqual(overviewView.keys({ params: ["run", "3"] }), ["run"]);
});

test("Folgenliste als Karten und leerer Zustand", () => {
  const node = episodesView.render({ route: { tab: "episodes", params: [] }, episodes: ready({ items: [episode] }) }, ctx());
  assert.deepEqual(links(node), ["#/episodes/9"]);
  assert.match(node.textContent, /1 Thema/);
  const empty = episodesView.render({ route: { tab: "episodes", params: [] }, episodes: ready({ items: [] }) }, ctx());
  assert.match(empty.textContent, /Noch keine Folge/);
});

test("Folgen-Detail mit Thema, Belegen, Links, Skript und ohne unsichere Links", () => {
  const detail = {
    episode, notes: ["Ersatzstimme genutzt"], exportPath: null, exportStatus: null,
    script: { dialogue: [{ speaker: "A", text: "Willkommen zurück" }], closing: [{ text: "Die Links findest du in der App" }] },
    topics: [{
      id: 21, position: 1, title: "Neues Modell", summary: "Kurz gesagt.", isMain: true, isTip: true, imageUrl: "javascript:alert(1)",
      facts: [{ text: "Belegt", sourceUrl: "https://a.example/x" }], openQuestions: ["Preis?"],
      links: [{ type: "REPO", url: "https://github.com/x/y", label: "Repo" }, { type: "DEMO", url: "javascript:alert(1)", label: "Böse" }],
      sourceUrls: ["https://a.example/x"], suggestion: { projectName: "NewsPlug", idea: "Ausprobieren" }, rating: null,
    }],
  };
  const node = episodesView.render({ route: { tab: "episodes", params: ["9"] }, episode: ready(detail) }, ctx());
  const text = node.textContent;
  for (const expected of ["KI-Woche", "Hauptthema", "Tipp", "Belegt", "Preis?", "Einsatzvorschlag für NewsPlug", "Repo", "Willkommen zurück", "Ersatzstimme genutzt"]) {
    assert.ok(text.includes(expected), expected);
  }
  assert.equal(node.querySelector("img"), null);
  assert.ok(links(node).every((href) => href.startsWith("#/") || href.startsWith("https://")));
  assert.ok(node.querySelector("audio"));
});

test("Kopfzeile: Knopf bleibt derselbe und ist bei aktivem Lauf gesperrt", () => {
  const statusNode = new FakeElement("div");
  const actionsNode = new FakeElement("div");
  const c = ctx();
  const idleStatus = { enabled: true, nextRunAt: null, activeRun: null, lastRun: { id: 2, status: "BLOCKED", message: "Claude fehlt" } };
  renderHeader({ status: ready(idleStatus), starting: false, notice: null }, c, { statusNode, actionsNode });
  const button = actionsNode.querySelector("button");
  assert.equal(button.disabled, false);
  assert.match(statusNode.textContent, /Letzter Lauf blockiert: Claude fehlt/);
  assert.ok(links(statusNode).includes("#/overview/run/2"));

  renderHeader({ status: ready({ ...idleStatus, activeRun: { runId: 4, status: "RUNNING", step: "SPEECH" } }), starting: false, notice: null },
    c, { statusNode, actionsNode });
  assert.equal(actionsNode.querySelector("button"), button);
  assert.equal(button.disabled, true);
  assert.match(statusNode.textContent, /Lauf: Vertone/);
});

test("Projekte: Steckbrief, Zustand, Notizen und Aktionen", () => {
  const calls = [];
  const actions = {
    addProject: () => calls.push("add"), loadProjects() {}, saveProjectNotes: (id, notes) => calls.push(["notes", id, notes]),
    refreshBrief: (id) => calls.push(["refresh", id]), removeProject: (id, name) => calls.push(["remove", id, name]),
  };
  const project = {
    id: 4, name: "NewsPlug", path: "C:\Code\NewsPlug", enabled: true, notes: "Meine Notiz", briefStatus: "READY",
    briefUpdatedAt: "2026-12-08T05:00:00Z", brief: { purpose: "Podcast-App", stack: "C#, WPF", structure: "Core und App", openIssues: ["Tests"] },
  };
  const node = projectsView.render({ route: { tab: "projects", params: [] }, projects: ready({ items: [project] }) }, { actions });
  const text = node.textContent;
  for (const expected of ["NewsPlug", "Steckbrief aktuell", "Podcast-App", "C#, WPF", "Baustellen", "Tests", "Jetzt aktualisieren", "Entfernen"]) {
    assert.ok(text.includes(expected), expected);
  }
  assert.equal(node.querySelector("textarea").value, "Meine Notiz");
  for (const button of node.querySelectorAll("button")) button.click();
  assert.deepEqual(calls, ["add", ["notes", 4, "Meine Notiz"], ["refresh", 4], ["remove", 4, "NewsPlug"]]);

  const empty = projectsView.render({ route: { tab: "projects", params: [] }, projects: ready({ items: [] }) }, { actions });
  assert.match(empty.textContent, /Noch kein Projekt/);
});
