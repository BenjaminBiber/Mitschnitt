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
const { usageView } = await import("../wwwroot/js/views/usage.js");
const { interestsView } = await import("../wwwroot/js/views/interests.js");
const { renderHeader } = await import("../wwwroot/js/views/header.js");
const { onboardingView } = await import("../wwwroot/js/views/onboarding.js");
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

test("Übersicht zeigt Monatsverbrauch und offene Tipps", () => {
  const status = { enabled: true, nextRunAt: null, activeRun: null, lastRun: null, latestEpisode: null, openTips: 2,
    usage: { month: "2026-12", claudeCalls: 14, claudeCostUsd: 1.5, elevenlabsPercent: 82, xPercent: null } };
  const node = overviewView.render({ route: { tab: "overview", params: [] }, status: ready(status) }, ctx());
  assert.match(node.textContent, /Monatsverbrauch/);
  assert.match(node.textContent, /14 Aufrufe/);
  assert.match(node.textContent, /ElevenLabs 82\s%/);
  assert.match(node.textContent, /X kein Limit/);
  assert.match(node.textContent, /Offene Tipps2/);
  assert.ok(links(node).includes("#/usage"));
  assert.ok(links(node).includes("#/tips"));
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

test("Abgebrochener oder pausierter Lauf lässt sich erneut anstoßen", () => {
  const retried = [];
  const c = { ...ctx(), actions: { ...ctx().actions, retryRun: () => retried.push(true) } };
  const run = { id: 3, trigger: "MANUAL", status: "FAILED", startedAt: "2026-12-08T05:00:00Z", finishedAt: null, notes: [], steps: [], usage: [] };
  const detail = overviewView.render({ route: { tab: "overview", params: ["run", "3"] }, run: ready(run) }, c);
  detail.querySelector("button[data-action=retry-run]").click();
  assert.equal(retried.length, 1);

  const failed = { enabled: true, activeRun: null, latestEpisode: episode, lastRun: { id: 3, status: "BLOCKED", startedAt: "2026-12-08T05:00:00Z" } };
  const tiles = overviewView.render({ route: { tab: "overview", params: [] }, status: ready(failed) }, c);
  assert.match(tiles.textContent, /Lauf erneut anstoßen/);

  const paused = { ...failed, activeRun: { runId: 4, status: "PAUSED", message: "Kein Netz" }, lastRun: { id: 3, status: "SUCCEEDED" } };
  const pausedTiles = overviewView.render({ route: { tab: "overview", params: [] }, status: ready(paused) }, c);
  assert.match(pausedTiles.textContent, /Pausiert: Kein Netz/);
  pausedTiles.querySelector("button[data-action=retry-run]").click();
  assert.equal(retried.length, 2);

  const succeeded = { ...failed, lastRun: { id: 3, status: "SUCCEEDED" } };
  assert.doesNotMatch(overviewView.render({ route: { tab: "overview", params: [] }, status: ready(succeeded) }, c).textContent, /erneut anstoßen/);
});

test("Folgenliste als Archiv mit Kassetten und leerer Zustand", () => {
  const node = episodesView.render({ route: { tab: "episodes", params: [] }, episodes: ready({ items: [episode] }) }, ctx());
  assert.deepEqual(links(node), ["#/episodes/9"]);
  assert.match(node.textContent, /1 Thema/);
  assert.match(node.textContent, /009/);
  assert.match(node.textContent, /Ersatzstimme/);
  assert.match(node.textContent, /MITSCHNITT/);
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

test("Folgen-Detail: Daumen bewerten, aktiver Daumen nimmt zurück", () => {
  const rated = [];
  const detailWith = (rating) => ({
    episode, notes: [], script: null,
    topics: [{ id: 21, position: 1, title: "Neues Modell", summary: "Kurz.", facts: [], openQuestions: [], links: [], sourceUrls: [], rating }],
  });
  const context = { ...ctx(), actions: { ...ctx().actions, rateTopic: (id, value) => rated.push([id, value]) } };
  const render = (rating) => episodesView.render({ route: { tab: "episodes", params: ["9"] }, episode: ready(detailWith(rating)) }, context);
  const buttons = (node) => node.querySelectorAll("button").filter((b) => b.attributes["aria-pressed"] !== undefined);

  const [up, down] = buttons(render(null));
  assert.deepEqual([up.attributes["aria-pressed"], down.attributes["aria-pressed"]], ["false", "false"]);
  up.click();
  down.click();

  const [activeUp, otherDown] = buttons(render("UP"));
  assert.deepEqual([activeUp.attributes["aria-pressed"], otherDown.attributes["aria-pressed"]], ["true", "false"]);
  activeUp.click();
  otherDown.click();

  assert.deepEqual(rated, [[21, "UP"], [21, "DOWN"], [21, null], [21, "DOWN"]]);
});

test("Folgen: dieselbe Ansicht wechselt zwischen Archiv, Folge und Nachbarfolgen", () => {
  const c = ctx();
  const older = { ...episode, id: 8, title: "Davor", audioUrl: null };
  const list = ready({ items: [episode, older] });
  const detail = { episode, notes: [], script: null, topics: [] };
  const state = (params, extra = {}) => ({ route: { tab: "episodes", params }, episodes: list, episode: ready(detail), ...extra });

  const root = episodesView.render(state([]), c);
  assert.deepEqual(links(root), ["#/episodes/9", "#/episodes/8"]);
  assert.equal(root.querySelector("audio"), null);

  // Folge einlegen: gleiche Wurzel, Deck und Beitrag kommen dazu, die ältere Folge ist verlinkt.
  assert.equal(episodesView.render(state(["9"]), c), root);
  assert.ok(root.querySelector("audio"));
  assert.match(root.textContent, /Das ist die neueste Folge/);
  assert.match(root.textContent, /Ältere Folge008Davor/);
  assert.match(root.textContent, /MS\.009\.2026/);
  assert.equal(root.querySelector("aside").attributes["aria-hidden"], "false");

  // Auswerfen: zurück ins Archiv, kein Deck mehr.
  episodesView.render(state([]), c);
  assert.equal(root.querySelector("audio"), null);
  assert.equal(root.querySelector("aside").attributes["aria-hidden"], "true");

  // Folge ohne Ton: Deck ohne Audio, Ende des Archivs.
  episodesView.render(state(["8"], { episode: ready({ ...detail, episode: older }) }), c);
  assert.equal(root.querySelector("audio"), null);
  assert.match(root.textContent, /keine Audio/);
  assert.match(root.textContent, /Hier endet das Archiv/);
  episodesView.leave(c);
  assert.doesNotMatch(root.textContent, /Hier endet das Archiv/);
});

test("Folgen: Laden, unbekannte Folge und Neuzeichnen-Schlüssel", () => {
  const loading = episodesView.render({ route: { tab: "episodes", params: ["9"] }, episode: { status: "loading", data: null } }, ctx());
  assert.match(loading.textContent, /Lade Folge/);
  const missing = episodesView.render({ route: { tab: "episodes", params: ["9"] },
    episode: { status: "error", data: null, error: { code: "NOT_FOUND", message: "Diese Folge gibt es nicht." } } }, ctx());
  assert.match(missing.textContent, /Diese Folge gibt es nicht/);
  assert.ok(links(missing).includes("#/episodes"));
  assert.deepEqual(episodesView.keys(), ["episodes", "episode"]);

  const loaded = [];
  const actions = { loadEpisode: (id) => loaded.push(["episode", id]), loadEpisodes: () => loaded.push("list") };
  episodesView.enter({ actions, store: { get: () => ({ episodes: { data: { items: [] } } }) } }, { tab: "episodes", params: ["9"] });
  episodesView.enter({ actions, store: { get: () => ({ episodes: { data: null } }) } }, { tab: "episodes", params: ["9"] });
  episodesView.enter({ actions }, { tab: "episodes", params: [] });
  assert.deepEqual(loaded, [["episode", 9], ["episode", 9], "list", "list"]);
});

const usage = {
  month: "2026-03", currentMonth: "2026-03",
  claude: {
    calls: 3, inputTokens: 160, outputTokens: 40, webSearches: 3, reportedCostUsd: 0.75, durationMs: 3000,
    runs: [
      { runId: 7, status: "SUCCEEDED", startedAt: "2026-03-05T05:00:00Z", calls: 2, inputTokens: 150, outputTokens: 30, webSearches: 2, reportedCostUsd: 0.75, durationMs: 2000,
        steps: [{ step: "PREFILTER", calls: 1, inputTokens: 50, outputTokens: 10, webSearches: 0, reportedCostUsd: null, durationMs: 500 },
          { step: "ANALYZE", calls: 1, inputTokens: 100, outputTokens: 20, webSearches: 2, reportedCostUsd: 0.75, durationMs: 1500 }] },
      { runId: null, status: null, startedAt: null, calls: 1, inputTokens: 10, outputTokens: 10, webSearches: 1, reportedCostUsd: null, durationMs: 1000,
        steps: [{ step: "BRIEF", calls: 1, inputTokens: 10, outputTokens: 10, webSearches: 1, reportedCostUsd: null, durationMs: 1000 }] },
    ],
  },
  services: [
    { service: "ELEVENLABS", unit: "CREDITS", used: 46000, limit: 56000, percent: 82.14, warnAtPercent: 80, warningReached: true },
    { service: "X_API", unit: "USD", used: 2.5, limit: 10, percent: 25, warnAtPercent: 80, warningReached: false },
  ],
};

test("Verbrauch: Dienste gegen Limit, Claude je Lauf und Schritt", () => {
  const node = usageView.render({ route: { tab: "usage", params: [] }, usage: ready(usage) }, ctx());
  const text = node.textContent.replace(/[  ]/g, " ");
  for (const expected of ["März 2026", "ElevenLabs", "82 %", "Warnschwelle 80 % erreicht", "X (API)", "25 %", "Lauf 7", "erfolgreich", "Bewerte vor", "Analysiere",
    "Außerhalb eines Laufs", "3 Aufrufe", "Summe"]) {
    assert.ok(text.includes(expected), expected);
  }
  assert.equal(node.querySelectorAll("progress").length, 2);
  assert.equal(node.querySelector("section[data-service=X_API]").querySelector("progress").attributes.class, "meter meter--ok");
  assert.ok(links(node).includes("#/overview/run/7"));
  assert.ok(links(node).includes("#/usage/2026-02"));
  assert.equal(node.querySelector("span[aria-disabled=true]").tagName, "span");
});

test("Verbrauch: früherer Monat führt vor und zurück, leere Monate und Fehler", () => {
  const february = { ...usage, month: "2026-02", claude: { ...usage.claude, calls: 0, runs: [] } };
  const node = usageView.render({ route: { tab: "usage", params: ["2026-02"] }, usage: ready(february) }, ctx());
  assert.ok(links(node).includes("#/usage/2026-01"));
  assert.ok(links(node).includes("#/usage/2026-03"));
  assert.match(node.textContent, /keine Claude-Aufrufe/);
  assert.equal(usageView.render({ route: { tab: "usage", params: [] }, usage: { status: "loading", data: null } }, ctx()).querySelector("p").textContent, "Lade Verbrauch …");
  const failed = usageView.render({ route: { tab: "usage", params: [] }, usage: { status: "error", data: null, error: { message: "kaputt" } } }, ctx());
  assert.match(failed.textContent, /Verbrauch nicht verfügbar: kaputt/);
});

test("Verbrauch lädt beim Betreten den gewählten Monat", () => {
  const loaded = [];
  usageView.enter({ actions: { loadUsage: (month) => loaded.push(month) } }, { tab: "usage", params: ["2026-02"] });
  usageView.enter({ actions: { loadUsage: (month) => loaded.push(month) } }, { tab: "usage", params: [] });
  assert.deepEqual(loaded, ["2026-02", null]);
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

const { sourcesView } = await import("../wwwroot/js/views/sources.js");

test("Quellen gruppiert nach Typ mit Abruf, Fehler, Abrufweg; Schalten, Löschen, Hinzufügen mit Prüfung", async () => {
  const calls = [];
  const c = {
    actions: {
      loadSources() {},
      toggleSource: (id, enabled) => calls.push(["toggle", id, enabled]),
      deleteSource: (id, name) => calls.push(["delete", id, name]),
      addSource: async (input) => { calls.push(["add", input]); return "Diese Quelle gibt es schon."; },
    },
  };
  const items = [
    { id: 1, type: "X_ACCOUNT", value: "simonw", label: null, isShowcaseSource: false, enabled: true, lastFetchedAt: "2026-12-08T05:00:00Z",
      lastError: "Websuche ohne Treffer", fetchPath: "WEB_SEARCH", lastFetchPath: "X_API" },
    { id: 2, type: "HN_SHOW", value: "30", label: "Show HN", isShowcaseSource: true, enabled: false, lastFetchedAt: null, lastError: null,
      fetchPath: "DIRECT", lastFetchPath: null },
  ];
  const node = sourcesView.render({ sources: ready({ items }) }, c);

  const groups = node.querySelectorAll("section").filter((s) => s.attributes["data-type"]);
  assert.deepEqual(groups.map((g) => g.attributes["data-type"]), ["HN_SHOW", "X_ACCOUNT"]);
  const x = groups[1].textContent;
  assert.match(x, /@simonw/);
  assert.match(x, /Websuche ohne Treffer/);
  assert.match(x, /X-API \(zuletzt\), sonst Websuche/);
  assert.match(groups[0].textContent, /Noch nie abgerufen/);
  assert.match(groups[0].textContent, /Showcase/);

  groups[0].querySelector("button[data-action=toggle]").click();
  groups[1].querySelector("button[data-action=delete]").click();
  assert.deepEqual(calls, [["toggle", 2, true], ["delete", 1, "@simonw"]]);

  const select = node.querySelector("select");
  const value = node.querySelector("input[id=source-value]");
  const message = node.querySelector("p[role=alert]");
  select.value = "FEED";
  value.value = "kein link";
  node.querySelector("button[data-action=add]").click();
  assert.match(message.textContent, /http/);
  assert.equal(calls.length, 2);

  value.value = " https://a.example/feed ";
  node.querySelector("input[id=source-label]").value = "";
  node.querySelector("button[data-action=add]").click();
  await new Promise((resolve) => setTimeout(resolve, 0));
  assert.deepEqual(calls[2], ["add", { type: "FEED", value: "https://a.example/feed", label: null }]);
  assert.equal(message.textContent, "Diese Quelle gibt es schon.");
});

test("Quellen: Laden, Fehler und leerer Zustand", () => {
  const c = { actions: { loadSources() {} } };
  assert.match(sourcesView.render({ sources: { status: "loading", data: null, error: null } }, c).textContent, /Lade Quellen/);
  assert.match(sourcesView.render({ sources: { status: "error", data: null, error: { message: "weg" } } }, c).textContent, /Quellen nicht verfügbar: weg/);
  assert.match(sourcesView.render({ sources: ready({ items: [] }) }, c).textContent, /Noch keine Quelle/);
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

const interestItems = [
  { id: 1, name: "MCP-Server", description: "Model Context Protocol", predefined: true, selected: true, weight: 1.15 },
  { id: 2, name: "Neue Modelle", description: null, predefined: true, selected: false, weight: 1 },
  { id: 3, name: "Barrierefreiheit", description: "Screenreader", predefined: false, selected: false, weight: 0.5 },
];
const interestCtx = () => {
  const calls = [];
  const record = (name) => (...args) => { calls.push([name, ...args]); };
  const actions = {
    loadInterests: record("load"), closeInterestForm: record("close"), openInterestForm: record("open"),
    toggleInterest: (item, selected) => { calls.push(["toggle", item.id, selected]); return Promise.resolve(); },
    saveInterest: record("save"), deleteInterest: record("delete"),
  };
  return { calls, ctx: { actions } };
};
const interestState = (extra = {}) => ({ route: { tab: "interests", params: [] }, interests: ready({ items: interestItems }), interestForm: null, ...extra });

test("Themen: Kacheln mit Zustand, Gewicht und Umschalten", () => {
  const { calls, ctx: c } = interestCtx();
  const node = interestsView.render(interestState(), c);
  assert.match(node.textContent, /1 von 3 ausgewählt/);
  assert.match(node.textContent, /Gewicht 1,15/);
  const toggles = node.querySelectorAll("button[role=switch]");
  assert.equal(toggles.length, 3);
  assert.deepEqual(toggles.map((t) => t.attributes["aria-checked"]), ["true", "false", "false"]);
  toggles[1].click();
  toggles[0].click();
  assert.deepEqual(calls, [["toggle", 2, true], ["toggle", 1, false]]);
});

test("Themen: eigene Themen mit Bearbeiten und Löschen, leerer Zustand", () => {
  const { calls, ctx: c } = interestCtx();
  const node = interestsView.render(interestState(), c);
  node.querySelector("button[aria-label=\"Barrierefreiheit bearbeiten\"]");
  const own = node.querySelectorAll("li");
  assert.equal(own.length, 1);
  assert.match(own[0].textContent, /Barrierefreiheit/);
  assert.match(own[0].textContent, /Aus/);
  const [edit, remove] = own[0].querySelectorAll("button").slice(-2);
  edit.click();
  remove.click();
  assert.deepEqual(calls, [["open", 3], ["delete", interestItems[2]]]);

  const empty = interestsView.render(interestState({ interests: ready({ items: [interestItems[0]] }) }), c);
  assert.match(empty.textContent, /Noch keine eigenen Themen/);
});

test("Themen: Formular zeigt Entwurf und Fehler und sendet die Eingaben", () => {
  const { calls, ctx: c } = interestCtx();
  const form = { id: null, draft: { name: "MCP-Server", description: "x" }, busy: false, error: "Es gibt schon ein Thema „MCP-Server“." };
  const node = interestsView.render(interestState({ interestForm: form }), c);
  assert.match(node.textContent, /Eigenes Thema anlegen/);
  assert.match(node.textContent, /Es gibt schon ein Thema/);
  const input = node.querySelector("input");
  assert.equal(input.attributes.value, "MCP-Server");
  input.value = "Neu";
  node.querySelector("textarea").value = "x";
  const formNode = node.querySelector("form");
  let prevented = false;
  formNode.listeners.submit[0]({ preventDefault: () => { prevented = true; } });
  assert.ok(prevented);
  assert.deepEqual(calls, [["save", { id: null, name: "Neu", description: "x" }]]);
});

test("Themen: Laden, Fehler und Neuzeichnen-Schlüssel", () => {
  const { ctx: c } = interestCtx();
  assert.match(interestsView.render({ interests: { status: "loading", data: null } }, c).textContent, /Lade Themen/);
  const failed = interestsView.render({ interests: { status: "error", data: null, error: { message: "kaputt" } } }, c);
  assert.match(failed.textContent, /Themen nicht verfügbar: kaputt/);
  assert.deepEqual(interestsView.keys(), ["interests", "interestForm"]);
});

const onboardingData = {
  completed: false, minInterests: 3, selectedInterests: 1, claudeProfile: "standard", projects: 0, speechProvider: "elevenlabs",
  elevenLabsConfigured: false, outputFolder: null, sources: [{ type: "HN_STORIES", total: 1, enabled: 1, labels: ["Hacker News"] }],
};
const wizardOf = (extra = {}) => ({ step: 0, profile: "standard", check: null, checking: false, speechProvider: "windows", outputFolder: null, busy: false, error: null, ...extra });
const onboardingState = (wizard, extra = {}) => ({
  onboarding: wizard, onboardingState: ready(onboardingData), interests: ready({ items: interestItems }), interestForm: null,
  claudeProfiles: ready({ items: [{ key: "standard", label: "Standard-Anmeldung", isStandard: true }, { key: "privat", label: "privat", isStandard: false }], selected: "standard" }),
  voices: ready({ windows: [{ id: "v1", name: "Microsoft Katja", language: "de-DE" }], elevenLabsConfigured: false }),
  ...extra,
});
const onboardingCtx = () => {
  const calls = [];
  const record = (name) => (...args) => { calls.push([name, ...args]); };
  const actions = {
    ...interestCtx().ctx.actions, loadOnboarding: record("load"), setWizard: record("set"), checkClaude: record("check"),
    pickOutputFolder: record("pick"), completeOnboarding: record("complete"),
  };
  return { calls, ctx: { actions, drafts: { elevenLabsKey: "" } } };
};
const button = (node, action) => node.querySelector(`button[data-action=${action}]`);

test("Ersteinrichtung: Claude-Konto wählen, prüfen und Fehler mit Anleitung", () => {
  const { calls, ctx: c } = onboardingCtx();
  let node = onboardingView.render(onboardingState(wizardOf()), c);
  assert.match(node.textContent, /Schritt 1 von 6 · Claude-Konto/);
  assert.match(node.textContent, /Standard-Anmeldung/);
  assert.equal(button(node, "onboarding-next").attributes.disabled, "");
  assert.equal(button(node, "onboarding-back").attributes.disabled, "");
  assert.match(node.textContent, /Bitte das gewählte Konto prüfen/);
  node.querySelectorAll("input")[1].listeners.change[0]();
  button(node, "claude-check").click();
  assert.deepEqual(calls, [["set", { profile: "privat", error: null }], ["check"]]);

  const failed = { ok: false, status: "Auth", profile: "standard", message: "Claude ist mit der Standard-Anmeldung nicht angemeldet.", hint: "„/login“ ausführen.", detail: "401" };
  node = onboardingView.render(onboardingState(wizardOf({ check: failed })), c);
  assert.equal(node.querySelector("div[data-check=error]").attributes.role, "alert");
  assert.match(node.textContent, /nicht angemeldet.*„\/login“ ausführen.*Meldung: 401/);
  assert.equal(button(node, "onboarding-next").attributes.disabled, "");

  node = onboardingView.render(onboardingState(wizardOf({ check: { ...failed, ok: true, status: "Ok", message: "Claude 2.1.302 antwortet.", hint: null } })), c);
  assert.ok(node.querySelector("div[data-check=ok]"));
  assert.equal(button(node, "onboarding-next").attributes.disabled, undefined);
  button(node, "onboarding-next").click();
  assert.deepEqual(calls.at(-1), ["set", { step: 1, error: null }]);
});

test("Ersteinrichtung: Themen erst ab drei ausgewählten weiter", () => {
  const { ctx: c } = onboardingCtx();
  let node = onboardingView.render(onboardingState(wizardOf({ step: 1 })), c);
  assert.match(node.textContent, /ausgewählt sind 1/);
  assert.match(node.textContent, /Noch 2 Themen auswählen/);
  assert.equal(node.querySelectorAll("button[role=switch]").length, 3);
  assert.equal(button(node, "onboarding-next").attributes.disabled, "");

  const all = interestItems.map((item) => ({ ...item, selected: true }));
  node = onboardingView.render(onboardingState(wizardOf({ step: 1 }), { interests: ready({ items: all }) }), c);
  assert.equal(button(node, "onboarding-next").attributes.disabled, undefined);
});

test("Ersteinrichtung: Quellen, Projekte und Stimmen", () => {
  const { ctx: c } = onboardingCtx();
  assert.match(onboardingView.render(onboardingState(wizardOf({ step: 2 })), c).textContent, /Hacker News – 1 aktiv/);
  assert.match(onboardingView.render(onboardingState(wizardOf({ step: 3 })), c).textContent, /Projekte \(optional\)/);

  let node = onboardingView.render(onboardingState(wizardOf({ step: 4 })), c);
  assert.match(node.textContent, /Microsoft Katja/);
  assert.equal(node.querySelector("input[type=password]"), null);

  node = onboardingView.render(onboardingState(wizardOf({ step: 4, speechProvider: "elevenlabs" })), c);
  const next = button(node, "onboarding-next");
  assert.equal(next.attributes.disabled, "");
  const key = node.querySelector("input[type=password]");
  key.listeners.input[0]({ target: { value: "sk-1" } });
  assert.equal(c.drafts.elevenLabsKey, "sk-1");
  assert.equal(next.disabled, false);
});

test("Ersteinrichtung: Ausgabeordner wählen und mit Fertig abschließen", () => {
  const { calls, ctx: c } = onboardingCtx();
  let node = onboardingView.render(onboardingState(wizardOf({ step: 5 })), c);
  assert.match(node.textContent, /Kein Ausgabeordner/);
  button(node, "pick-output").click();
  node = onboardingView.render(onboardingState(wizardOf({ step: 5, outputFolder: "D:\\Podcasts", error: "Bitte mindestens 3 Themen auswählen." })), c);
  assert.match(node.textContent, /D:\\Podcasts/);
  assert.match(node.textContent, /Bitte mindestens 3 Themen/);
  button(node, "onboarding-complete").click();
  assert.deepEqual(calls, [["pick"], ["complete"]]);
});

test("Ersteinrichtung: Laden, Fehler und Kopfzeile ohne Start", () => {
  const { ctx: c } = onboardingCtx();
  assert.match(onboardingView.render({ onboardingState: { status: "loading", data: null } }, c).textContent, /Lade Ersteinrichtung/);
  assert.match(onboardingView.render({ onboardingState: { status: "error", data: null, error: { message: "weg" } } }, c).textContent, /nicht verfügbar: weg/);

  const statusNode = new FakeElement("div");
  const actionsNode = new FakeElement("div");
  renderHeader({ status: ready({ enabled: true, onboardingCompleted: false, activeRun: null, lastRun: null }), starting: false, notice: null }, ctx(), { statusNode, actionsNode });
  assert.equal(actionsNode.querySelector("button").disabled, true);
  assert.equal(actionsNode.querySelector("button").title, "Erst die Ersteinrichtung abschließen");
});

const { settingsView } = await import("../wwwroot/js/views/settings.js");

const updateData = { status: "Available", currentVersion: "0.1.0", availableVersion: "0.2.0", notes: "- Auto-Update", progress: 0, error: null, checkedAt: null };

const ABOUT_ROUTE = { tab: "settings", params: ["about"] };

function updateCtx() {
  const calls = [];
  let state = { route: ABOUT_ROUTE };
  const store = { get: () => state, set: (patch) => { state = { ...state, ...(typeof patch === "function" ? patch(state) : patch) }; } };
  const bridge = { request: () => new Promise(() => {}) };
  return { calls, ctx: { store, bridge, actions: { loadUpdate: () => calls.push("load"), checkUpdate: () => calls.push("check"), installUpdate: () => calls.push("install") } } };
}

const aboutState = (update) => ({ route: ABOUT_ROUTE, update });

test("Über/Updates: zeigt Version, gefundenes Update und löst Suche und Installation aus", () => {
  const { calls, ctx: c } = updateCtx();
  settingsView.enter(c, ABOUT_ROUTE);
  const node = settingsView.render(aboutState(ready(updateData)), c);
  assert.equal(node.querySelector("strong").textContent, "0.1.0");
  assert.match(node.textContent, /Version 0\.2\.0 ist verfügbar/);
  assert.match(node.textContent, /Auto-Update/);
  node.querySelectorAll("button")[0].click();
  node.querySelectorAll("button")[1].click();
  assert.deepEqual(calls, ["load", "check", "install"]);
});

test("Über/Updates: ohne Update gibt es keinen Installieren-Knopf, die Suche ist gesperrt, solange sie läuft", () => {
  const { ctx: c } = updateCtx();
  const upToDate = settingsView.render(aboutState(ready({ ...updateData, status: "UpToDate", availableVersion: null })), c);
  assert.equal(upToDate.querySelectorAll("button").length, 1);
  const checking = settingsView.render(aboutState(ready({ ...updateData, status: "Checking" })), c);
  assert.equal(checking.querySelector("button").attributes.disabled, "");
});

test("Über/Updates: Laden, Fehler und Neuzeichnen-Schlüssel", () => {
  const { ctx: c } = updateCtx();
  assert.match(settingsView.render(aboutState({ status: "loading", data: null }), c).textContent, /Lade Update-Stand/);
  const failed = settingsView.render(aboutState({ status: "error", data: null, error: { message: "kaputt" } }), c);
  assert.match(failed.textContent, /Update-Stand nicht verfügbar: kaputt/);
  assert.deepEqual(settingsView.keys(ABOUT_ROUTE), ["update", "settingsMessage"]);
});

const { tipsView } = await import("../wwwroot/js/views/tips.js");

test("Tipps: Zustand, Grund, Folgenlink und Löschen nur für offene", () => {
  const deleted = [];
  const c = { actions: { loadTips() {}, addTip() {}, deleteTip: (item) => deleted.push(item.id) } };
  const items = [
    { id: 3, url: "https://example.com/neu", note: "schau", status: "OPEN", createdAt: "2026-12-08T05:00:00Z" },
    { id: 2, url: "https://example.com/gut", status: "TAKEN", episodeId: 9, createdAt: "2026-12-07T05:00:00Z" },
    { id: 1, url: "https://example.com/weg", status: "REJECTED", reason: "keine belegte Aussage.", createdAt: "2026-12-06T05:00:00Z" },
  ];
  const node = tipsView.render({ tips: ready({ items }), tipForm: null }, c);
  assert.match(node.textContent, /Offen/);
  assert.match(node.textContent, /Übernommen/);
  assert.match(node.textContent, /Grund: keine belegte Aussage\./);
  assert.ok(links(node).includes("#/episodes/9"));
  const removeButtons = node.querySelectorAll("button").filter((b) => /Löschen/.test(b.textContent));
  assert.equal(removeButtons.length, 1);
  removeButtons[0].click();
  assert.deepEqual(deleted, [3]);

  const failed = tipsView.render({ tips: ready({ items: [] }), tipForm: { draft: { url: "x", note: "" }, error: "Die Adresse muss mit http:// oder https:// beginnen und vollständig sein." } }, c);
  assert.match(failed.textContent, /Noch keine Tipps/);
  assert.match(failed.textContent, /http:\/\/ oder https:\/\//);
  assert.match(tipsView.render({ tips: { status: "loading", data: null } }, c).textContent, /Lade Tipps/);
  assert.deepEqual(tipsView.keys(), ["tips", "tipForm"]);
});
