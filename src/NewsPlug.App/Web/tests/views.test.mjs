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
const { interestsView } = await import("../wwwroot/js/views/interests.js");
const { renderHeader } = await import("../wwwroot/js/views/header.js");
const { onboardingView } = await import("../wwwroot/js/views/onboarding.js");
const { createPlayerCache } = await import("../wwwroot/js/player.js");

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
