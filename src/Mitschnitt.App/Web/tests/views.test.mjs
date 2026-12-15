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
/** Dialog-Element aus index.html: merkt sich, ob es offen ist und ob es sich gerade schließt. */
class FakeDialog extends FakeElement {
  constructor() {
    super("dialog");
    this.open = false;
    const names = new Set();
    this.classList = { add: (name) => names.add(name), remove: (name) => names.delete(name), contains: (name) => names.has(name) };
  }
  showModal() { this.open = true; }
  close() { this.open = false; }
}
const dialogHost = new FakeDialog();
globalThis.Node = FakeNode;
globalThis.document = {
  createElement: (tag) => new FakeElement(tag), createTextNode: (text) => new FakeText(text),
  getElementById: (id) => (id === "dialog" ? dialogHost : null),
};

const { dismissDialog } = await import("../wwwroot/js/dialog.js");
/** Schickt das Formular im offenen Dialog ab und wartet auf die Antwort der Aktion. */
const submitDialog = () => dialogHost.querySelector("form").listeners.submit[0]({ preventDefault() {} });
const dialogError = () => dialogHost.querySelector("p[role=alert]");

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
  topicCount: 1, isNothing: false, usesFallbackVoice: true, audioUrl: "https://media.mitschnitt.invalid/2026/9.mp3",
};
const started = [];
const ctx = () => ({ players: createPlayerCache(), actions: { startRun: () => started.push(true), loadStatus() {}, openFolder() {}, deleteEpisode() {} } });
const links = (node) => node.querySelectorAll("a").map((a) => a.attributes.href);

test("Übersicht mit Kennzahlen und letzter Folge als Kassette, die in den Beitrag führt", () => {
  const status = { enabled: true, nextRunAt: null, activeRun: { runId: 3, status: "RUNNING", step: "ANALYZE", item: "2/6" },
    lastRun: { id: 3, status: "RUNNING", startedAt: "2026-12-08T05:00:00Z" }, latestEpisode: episode };
  const node = overviewView.render({ route: { tab: "overview", params: [] }, status: ready(status) }, ctx());
  assert.match(node.textContent, /Aktueller LaufAnalysiere 2\/6Lauf 3/);
  assert.match(node.textContent, /KI-Woche/);
  assert.match(node.textContent, /Ersatzstimme/);
  // Gespielt wird im Archiv: kein Player auf der Übersicht, die Kassette ist ein Link zur Folge.
  assert.equal(node.querySelector("audio"), null);
  // Titel, Knopf und Kassette öffnen den Beitrag; die Kopfzeile führt ins Archiv.
  assert.equal(links(node).filter((href) => href === "#/episodes/9").length, 3);
  assert.ok(links(node).includes("#/episodes"));
  assert.match(node.textContent, /Letzte Folge/);
  assert.match(node.textContent, /Band 009/);
  assert.match(node.textContent, /Erschienen.*Länge6:12 Min\.Inhalt1 Thema/);
  assert.match(node.textContent, /Folge öffnen/);
  assert.ok(links(node).includes("#/overview/run/3"));
});

test("Übersicht: Kennzahlen führen in ihre Bereiche", () => {
  const status = { enabled: true, nextRunAt: "2026-12-11T05:00:00Z", activeRun: null, lastRun: { id: 3, status: "SUCCEEDED", finishedAt: "2026-12-08T05:41:00Z" },
    latestEpisode: null, openTips: 0 };
  const node = overviewView.render({ route: { tab: "overview", params: [] }, status: ready(status) }, ctx());
  assert.deepEqual(links(node), ["#/settings/schedule", "#/overview/run/3", "#/usage", "#/tips"]);
  assert.match(node.textContent, /Nächster Termin/);
  assert.match(node.textContent, /Keiner wartet/);
  const off = overviewView.render({ route: { tab: "overview", params: [] }, status: ready({ ...status, enabled: false }) }, ctx());
  assert.match(off.textContent, /AbgeschaltetHauptschalter ist aus/);
  assert.ok(links(off).includes("#/settings/general"));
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

test("Lauf-Detail zeigt bei Quellen Anbieter-Zeichen und Namen statt der Kennung", () => {
  const run = { id: 2, trigger: "CATCH_UP", status: "RUNNING", startedAt: "2026-12-11T09:57:00Z", finishedAt: null, notes: [], usage: [],
    steps: [
      { step: "COLLECT_DIRECT", itemKey: "", status: "RUNNING", attempts: 1 },
      { step: "COLLECT_DIRECT", itemKey: "source:6", status: "DONE", attempts: 1,
        source: { id: 6, type: "REDDIT", value: "LocalLLaMA", label: null } },
      { step: "COLLECT_DIRECT", itemKey: "source:9", status: "DONE", attempts: 1 },
    ] };
  const node = overviewView.render({ route: { tab: "overview", params: ["run", "2"] }, run: ready(run) }, ctx());
  const cells = node.querySelectorAll("tr").slice(1).map((row) => row.querySelectorAll("td")[1]);
  assert.equal(cells[1].querySelector("use").attributes.href, "#i-src-reddit");
  assert.match(cells[1].textContent, /r\/LocalLLaMA/);
  assert.doesNotMatch(cells[1].textContent, /source:6/);
  assert.equal(cells[0].textContent, "–");
  assert.equal(cells[2].textContent, "source:9");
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
      background: [{ question: "Wie funktioniert das?", answer: "Grundsätzlich so.", sourceUrl: "https://wiki.example/x" }, { question: "Böse", answer: "x", sourceUrl: "javascript:alert(1)" }],
      links: [{ type: "REPO", url: "https://github.com/x/y", label: "Repo" }, { type: "DEMO", url: "javascript:alert(1)", label: "Böse" }],
      sourceUrls: ["https://a.example/x"], suggestion: { projectName: "Mitschnitt", idea: "Ausprobieren" }, rating: null,
    }],
  };
  const node = episodesView.render({ route: { tab: "episodes", params: ["9"] }, episode: ready(detail) }, ctx());
  const text = node.textContent;
  for (const expected of ["KI-Woche", "Hauptthema", "Tipp", "Belegt", "Wie funktioniert das?", "Grundsätzlich so.", "Preis?", "Einsatzidee", "für Mitschnitt", "Ausprobieren", "Repo", "Willkommen zurück", "Ersatzstimme genutzt"]) {
    assert.ok(text.includes(expected), expected);
  }
  // Belege, Hintergrund und offene Fragen sind eingeklappt und lassen sich aufklappen.
  const toggles = node.querySelectorAll("button").filter((b) => b.attributes["aria-expanded"] !== undefined);
  assert.deepEqual(toggles.map((b) => [b.textContent.replace(/[a-z_]+(?=[A-Z])/, ""), b.attributes["aria-expanded"]]), [["Belege1add", "false"], ["Hintergrund1add", "false"], ["Offene Fragen1add", "false"]]);
  assert.ok(!text.includes("Böse"));
  toggles[0].click();
  assert.equal(toggles[0].attributes["aria-expanded"], "true");
  assert.equal(node.querySelector("img"), null);
  assert.ok(links(node).every((href) => href.startsWith("#/") || href.startsWith("https://")));
  assert.ok(node.querySelector("audio"));
});

test("Folgen-Detail: An Telegram senden nennt den Chat und ruft die Aktion", async () => {
  const detail = { episode, notes: [], script: null, topics: [] };
  const sent = [];
  const telegramCtx = (settings) => ({
    ...ctx(),
    store: { get: () => ({ settings }) },
    actions: { ...ctx().actions, sendToTelegram: async (id) => sent.push(id) },
  });
  const button = (node) => node.querySelectorAll("button").find((b) => b.textContent.includes("An Telegram senden"));
  const state = { route: { tab: "episodes", params: ["9"] }, episode: ready(detail) };

  assert.match(button(episodesView.render(state, telegramCtx(undefined))).textContent, /an den verbundenen Chat/);
  assert.match(button(episodesView.render(state, telegramCtx(ready({ telegram: { chatId: null } })))).textContent, /Einstellungen › Telegram verbinden/);
  const connected = button(episodesView.render(state, telegramCtx(ready({ telegram: { chatId: 42, chatName: "Ben" } }))));
  assert.match(connected.textContent, /an Ben/);
  connected.click();
  await new Promise((resolve) => setTimeout(resolve, 0));
  assert.deepEqual(sent, [episode.id]);
});

test("Folgen-Detail: Abbildung ist ein Knopf, der sie im Vollbild zeigt", () => {
  const detail = {
    episode, notes: [], script: null,
    topics: [{ id: 21, position: 1, title: "Neues Modell", summary: "Kurz.", imageUrl: "https://img.example/a.png", facts: [], openQuestions: [], links: [], sourceUrls: [], rating: null }],
  };
  const node = episodesView.render({ route: { tab: "episodes", params: ["9"] }, episode: ready(detail) }, ctx());
  const open = node.querySelectorAll("button").find((b) => b.attributes["aria-label"] === "Abb. 1 im Vollbild zeigen");
  assert.ok(open);
  assert.equal(open.querySelector("img").attributes.src, "https://img.example/a.png");
  open.click(); // ohne Fenster bleibt der Klick folgenlos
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

test("Folgen-Detail: nach Daumen runter lässt sich ein Grund angeben", () => {
  const rated = [];
  const detailWith = (rating, ratingReason = null) => ({
    episode, notes: [], script: null,
    topics: [{ id: 21, position: 1, title: "Großer Grubber", summary: "Kurz.", facts: [], openQuestions: [], links: [], sourceUrls: [], rating, ratingReason }],
  });
  const context = { ...ctx(), actions: { ...ctx().actions, rateTopic: (...args) => rated.push(args) } };
  const render = (...args) => episodesView.render({ route: { tab: "episodes", params: ["9"] }, episode: ready(detailWith(...args)) }, context);

  assert.equal(render(null).querySelector("form[data-topic=21]"), null);
  assert.equal(render("UP").querySelector("form[data-topic=21]"), null);

  const form = render("DOWN").querySelector("form[data-topic=21]");
  const input = form.querySelector("input");
  assert.equal(input.attributes.maxlength, "300");
  input.value = "  Maschine zu groß für meinen Betrieb ";
  form.listeners.submit[0]({ preventDefault() {} });
  input.value = "   ";
  form.listeners.submit[0]({ preventDefault() {} });

  const saved = render("DOWN", "zu teuer").querySelector("form[data-topic=21]");
  assert.equal(saved.querySelector("input").attributes.value, "zu teuer");
  assert.match(saved.textContent, /Grund ändern/);

  assert.deepEqual(rated, [[21, "DOWN", "Maschine zu groß für meinen Betrieb"], [21, "DOWN", null]]);
});

test("Folgen-Detail: Quelle sperren bietet Konten und Domains des Themas an", async () => {
  const blocked = [];
  const detail = {
    episode, notes: [], script: null,
    topics: [{
      id: 21, position: 1, title: "Neues Modell", summary: "Kurz.", openQuestions: [], rating: null,
      facts: [{ text: "Aussage", sourceUrl: "https://www.reddit.com/r/LocalLLaMA/comments/1/" }],
      links: [{ type: "REPO", url: "https://github.com/octocat/tool", label: "Repo" }],
      background: [{ question: "Was ist das?", answer: "Ein Werkzeug.", sourceUrl: "https://lexikon.example.org/werkzeug" }],
      sourceUrls: ["https://news.beispiel.de/artikel"],
    }],
  };
  const context = {
    ...ctx(),
    actions: { ...ctx().actions, rateTopic() {}, addBlock: async (input) => { blocked.push(input); return blocked.length === 1 ? "Das ist schon gesperrt." : null; } },
  };
  const node = episodesView.render({ route: { tab: "episodes", params: ["9"] }, episode: ready(detail) }, context);

  node.querySelector("button[data-action=topic-block]").click();
  assert.equal(dialogHost.open, true);
  const options = dialogHost.querySelectorAll("button[data-action=block-option]");
  assert.deepEqual(options.map((b) => b.querySelector("strong").textContent),
    ["news.beispiel.de", "r/localllama", "reddit.com", "lexikon.example.org", "github.com/octocat", "github.com"]);

  for (const handler of options[1].listeners.click) await handler();
  assert.match(dialogError().textContent, /schon gesperrt/);
  for (const handler of options[0].listeners.click) await handler();
  assert.deepEqual(blocked, [{ kind: "SUBREDDIT", value: "localllama" }, { kind: "DOMAIN", value: "news.beispiel.de" }]);
  dismissDialog();

  // Ohne verwertbare Adresse gibt es den Knopf nicht.
  const plain = { ...detail, topics: [{ ...detail.topics[0], facts: [], links: [], background: [], sourceUrls: [] }] };
  assert.equal(episodesView.render({ route: { tab: "episodes", params: ["9"] }, episode: ready(plain) }, context)
    .querySelector("button[data-action=topic-block]"), null);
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

test("Verbrauch: Dienste als Füllstand, Claude mit Kennzahlen, Diagrammen und Läufen zum Aufklappen", () => {
  const node = usageView.render({ route: { tab: "usage", params: [] }, usage: ready(usage) }, ctx());
  const text = node.textContent.replace(/[  ]/g, " ");
  for (const expected of ["März 2026", "ElevenLabs", "82 %", "Warnschwelle 80 % erreicht", "X (API)", "25 %", "Lauf 7", "erfolgreich", "Bewerte vor", "Analysiere",
    "Außerhalb eines Laufs", "2 Aufrufe", "Summe", "Warnung ab 80 %", "10.000 Credits frei", "Aufrufe3", "Kosten je Lauf", "Kosten je Schritt"]) {
    assert.ok(text.includes(expected), expected);
  }
  assert.equal(node.querySelector("section[data-service=ELEVENLABS]").attributes.class, "gauge gauge--warn");
  assert.equal(node.querySelector("section[data-service=X_API]").attributes.class, "gauge gauge--ok");
  // Zwei Säulen (Lauf 7 und die Aufrufe außerhalb), dazu je Lauf eine aufklappbare Zeile mit Tabelle.
  assert.deepEqual(node.querySelectorAll("a[role=listitem]").map((a) => a.attributes.href), ["#/overview/run/7"]);
  assert.equal(node.querySelectorAll("span[role=listitem]").length, 1);
  assert.equal(node.querySelectorAll("details").length, 2);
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

test("Quellen als Kacheln je Typ mit Abruf, Fehler, Abrufweg; Schalten, Löschen, Hinzufügen mit Prüfung", async () => {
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
  // Trennstrich je Typ mit Zählung; ausgeschaltete und fehlerhafte Kacheln sind gekennzeichnet.
  assert.equal(groups[0].querySelector("h2").textContent, "Show HN0 von 1 an");
  assert.equal(groups[1].querySelector("h2").textContent, "X-Account1");
  assert.deepEqual(node.querySelectorAll("li").map((li) => li.attributes.class), ["source-tile is-off", "source-tile has-error"]);

  for (const handler of groups[0].querySelector("input").listeners.change) handler({ target: { checked: true } });
  groups[1].querySelector("button[data-action=delete]").click();
  assert.deepEqual(calls, [["toggle", 2, true], ["delete", 1, "@simonw"]]);

  assert.match(node.textContent, /2 Quellen1 an1 mit Fehler/);

  // Hinzufügen läuft über den Dialog: erst die Prüfung je Typ, dann die Antwort der App.
  assert.equal(node.querySelector("select"), null);
  node.querySelector("button[data-action=source-add]").click();
  assert.equal(dialogHost.open, true);
  assert.match(dialogHost.textContent, /Quelle hinzufügen/);
  const select = dialogHost.querySelector("select");
  const value = dialogHost.querySelector("input[id=source-value]");
  select.value = "FEED";
  value.value = "kein link";
  await submitDialog();
  assert.match(dialogError().textContent, /http/);
  assert.equal(calls.length, 2);

  value.value = " https://a.example/feed ";
  dialogHost.querySelector("input[id=source-label]").value = "";
  await submitDialog();
  assert.deepEqual(calls[2], ["add", { type: "FEED", value: "https://a.example/feed", label: null }]);
  assert.match(dialogError().textContent, /Diese Quelle gibt es schon\./);
  assert.equal(dialogHost.open, true);
  dismissDialog();
  assert.equal(dialogHost.open, false);
});

test("Quellen: Vorschläge für meine Themen im Dialog anhaken und übernehmen", async () => {
  const calls = [];
  const items = [
    { type: "REDDIT", value: "LocalLLaMA", label: "r/LocalLLaMA", channelIds: [1], tiles: ["Lokale Modelle"], access: "free", reason: "lokal", checked: true, isShowcaseSource: false, exists: false },
    { type: "FEED", value: "https://paid.example/feed", label: "Bezahlt", channelIds: [1], tiles: ["Lokale Modelle"], access: "paid", reason: "teuer", checked: false, isShowcaseSource: false, exists: false },
    { type: "HN_STORIES", value: "100", label: "Hacker News", channelIds: [1], tiles: [], access: "free", reason: "allgemein", checked: true, isShowcaseSource: false, exists: true },
  ];
  const c = {
    actions: {
      loadSources() {},
      fetchSuggestions: async () => items,
      adoptSources: async (payload) => { calls.push(payload); return null; },
    },
  };
  const node = sourcesView.render({ sources: ready({ items: [] }) }, c);
  assert.match(node.textContent, /Vorschläge für meine Themen/);
  node.querySelector("button[data-action=source-suggest]").click();
  await new Promise((resolve) => setTimeout(resolve, 0));
  assert.equal(dialogHost.open, true);
  assert.match(dialogHost.textContent, /Vorschläge für deine Themen/);
  assert.match(dialogHost.textContent, /3 Vorschläge, davon 1 schon eingetragen · 1 angehakt/);
  const boxes = dialogHost.querySelectorAll("input[type=checkbox]");
  assert.equal(boxes.length, 2);
  boxes[1].listeners.change[0]({ target: { checked: true } });
  assert.match(dialogHost.textContent, /2 angehakt/);
  await submitDialog();
  assert.deepEqual(calls, [{ items: [
    { type: "REDDIT", value: "LocalLLaMA", label: "r/LocalLLaMA", isShowcaseSource: false, channelIds: [1] },
    { type: "FEED", value: "https://paid.example/feed", label: "Bezahlt", isShowcaseSource: false, channelIds: [1] },
  ] }]);
  dismissDialog();
});

test("Quellen: privater Feed ohne Adresse in der Kachel, Hinzufügen und Ersetzen im Dialog", async () => {
  const calls = [];
  const c = {
    actions: {
      loadSources() {},
      toggleSource() {},
      deleteSource() {},
      addPrivateFeed: async (input) => { calls.push(["add", input]); return "Feed nicht lesbar: Zugriff verweigert (403)."; },
      replacePrivateFeed: async (id, url) => { calls.push(["replace", id, url]); return null; },
    },
  };
  const items = [{ id: 5, type: "FEED", value: "privat:abc", label: "Abo", isPrivate: true, host: "beispiel.substack.com", isShowcaseSource: false,
    enabled: true, lastFetchedAt: null, lastError: null, fetchPath: "DIRECT", lastFetchPath: null }];
  const node = sourcesView.render({ sources: ready({ items }) }, c);
  assert.match(node.textContent, /Privater Feed · beispiel\.substack\.com/);
  assert.doesNotMatch(node.textContent, /privat:abc/);
  assert.equal(node.querySelector("strong").attributes.title, "Abo");

  node.querySelector("button[data-action=source-private]").click();
  assert.match(dialogHost.textContent, /Substack/);
  dialogHost.querySelector("input[id=private-url]").value = "kein link";
  await submitDialog();
  assert.match(dialogError().textContent, /http/);
  dialogHost.querySelector("input[id=private-url]").value = " https://a.example/feed?token=GEHEIM ";
  dialogHost.querySelector("input[id=private-label]").value = "Abo";
  await submitDialog();
  assert.deepEqual(calls[0], ["add", { url: "https://a.example/feed?token=GEHEIM", label: "Abo" }]);
  assert.match(dialogError().textContent, /403/);
  dismissDialog();

  node.querySelector("button[data-action=private-replace]").click();
  assert.equal(dialogHost.querySelector("input[id=private-label]"), null);
  dialogHost.querySelector("input[id=private-url]").value = "https://a.example/feed?token=NEU";
  await submitDialog();
  assert.deepEqual(calls[1], ["replace", 5, "https://a.example/feed?token=NEU"]);
  dismissDialog();
});

test("Quellen: Sperrliste ansehen, hinzufügen, aufheben; gesperrte Kachel und Quelle sperren", async () => {
  const calls = [];
  const c = {
    actions: {
      loadSources() {}, loadBlocks() {},
      toggleSource() {}, deleteSource() {},
      blockSource: (id, name) => calls.push(["blockSource", id, name]),
      removeBlock: (id, label) => calls.push(["remove", id, label]),
      addBlock: async (input) => { calls.push(["add", input]); return null; },
    },
  };
  const items = [
    { id: 1, type: "REDDIT", value: "LocalLLaMA", label: null, isShowcaseSource: false, enabled: true, lastFetchedAt: null, lastError: null,
      fetchPath: "WEB_SEARCH", lastFetchPath: null, blocked: true },
    { id: 2, type: "FEED", value: "https://a.example/feed", label: "A", isShowcaseSource: false, enabled: true, lastFetchedAt: null, lastError: null,
      fetchPath: "DIRECT", lastFetchPath: null, blocked: false },
    { id: 3, type: "HN_STORIES", value: "100", label: null, isShowcaseSource: false, enabled: true, lastFetchedAt: null, lastError: null,
      fetchPath: "DIRECT", lastFetchPath: null, blocked: false },
  ];
  const blocks = [
    { id: 7, kind: "SUBREDDIT", value: "localllama", createdAt: "2026-12-10T08:00:00Z" },
    { id: 8, kind: "DOMAIN", value: "beispiel.de", createdAt: "2026-12-10T08:00:00Z" },
  ];
  const node = sourcesView.render({ sources: ready({ items }), blocks: ready({ items: blocks }) }, c);

  const reddit = node.querySelectorAll("li").find((li) => String(li.attributes["data-id"]) === "1");
  assert.match(reddit.attributes.class, /is-blocked/);
  assert.match(reddit.textContent, /gesperrt/);
  // Sperren nur für sperrbare, noch nicht gesperrte Quellen.
  const blockButtons = node.querySelectorAll("button[data-action=block]");
  assert.equal(blockButtons.length, 1);
  blockButtons[0].click();

  const section = node.querySelectorAll("section").find((s) => s.attributes["data-section"] === "blocks");
  assert.match(section.textContent, /Gesperrt2/);
  assert.match(section.textContent, /Subredditr\/localllama/);
  assert.match(section.textContent, /Domainbeispiel\.de/);
  section.querySelectorAll("button[data-action=unblock]")[1].click();
  assert.deepEqual(calls, [["blockSource", 2, "A"], ["remove", 8, "beispiel.de"]]);

  section.querySelector("button[data-action=block-add]").click();
  assert.match(dialogHost.textContent, /Sperre hinzufügen/);
  const value = dialogHost.querySelector("input[id=block-value]");
  value.value = "de";
  await submitDialog();
  assert.match(dialogError().textContent, /Domain angeben/);
  value.value = " https://www.Beispiel.org/x ";
  await submitDialog();
  assert.deepEqual(calls[2], ["add", { kind: "DOMAIN", value: "https://www.Beispiel.org/x" }]);
  dismissDialog();

  const empty = sourcesView.render({ sources: ready({ items: [] }), blocks: ready({ items: [] }) }, c);
  assert.match(empty.textContent, /Nichts gesperrt/);
});

test("Quellen: Vorschläge von Claude – Thema, Prüfstatus, nur Angehaktes übernehmen", async () => {
  const calls = [];
  const found = [
    { type: "FEED", value: "https://milch.example/feed", label: "Milch-Blog", channelIds: [], tiles: [], access: "free", reason: "Fachblog", checked: true,
      isShowcaseSource: false, exists: false, probe: { ok: true, message: "Feed lesbar, 3 Einträge." } },
    { type: "PAGE_WATCH", value: "https://kaputt.example/", label: "Kaputt", channelIds: [], tiles: [], access: "free", reason: "weg", checked: false,
      isShowcaseSource: false, exists: false, probe: { ok: false, message: "Adresse nicht gefunden (404)." } },
  ];
  let fail = true;
  const c = {
    actions: {
      loadSources() {},
      suggestWithClaude: async (input) => {
        calls.push(["claude", input]);
        if (fail) { fail = false; throw new Error("Das Limit des Claude-Abos ist erreicht."); }
        return found;
      },
      adoptSources: async (payload) => { calls.push(["adopt", payload]); return null; },
    },
  };
  const node = sourcesView.render({ sources: ready({ items: [] }) }, c);
  node.querySelector("button[data-action=source-claude]").click();
  assert.match(dialogHost.textContent, /Von Claude vorschlagen lassen/);
  await submitDialog();
  assert.match(dialogError().textContent, /Thema oder eine kurze Beschreibung/);
  assert.equal(calls.length, 0);

  dialogHost.querySelector("textarea").value = " Milchviehbetrieb mit Biogas ";
  await submitDialog();
  assert.match(dialogError().textContent, /Limit/);
  assert.ok(dialogHost.querySelector("textarea"), "nach dem Fehler bleibt die Eingabe");

  await submitDialog();
  assert.deepEqual(calls[1], ["claude", { topic: "Milchviehbetrieb mit Biogas" }]);
  assert.match(dialogHost.textContent, /2 Vorschläge · 1 angehakt/);
  assert.match(dialogHost.textContent, /Adresse nicht gefunden \(404\)/);
  assert.match(dialogHost.querySelector("button[type=submit]").textContent, /Auswahl übernehmen/);
  assert.equal(dialogHost.open, true);
  await submitDialog();
  assert.deepEqual(calls[2], ["adopt", { items: [{ type: "FEED", value: "https://milch.example/feed", label: "Milch-Blog", isShowcaseSource: false, channelIds: [] }] }]);
  dismissDialog();
});

test("Themen: eigenes Thema öffnet die Vorschläge von Claude mit dem Thema", async () => {
  const { ctx: c } = interestCtx();
  const calls = [];
  c.actions.suggestWithClaude = async (input) => { calls.push(input); return []; };
  const items = [{ id: 7, name: "Kartoffelroder", description: null, predefined: false, selected: true, weight: 1, channelId: 1 }];
  const node = interestsView.render(interestState({ interests: ready({ items, channels }) }), c);
  node.querySelectorAll("button").find((b) => "data-interest-claude" in b.attributes).click();
  assert.match(dialogHost.textContent, /Thema: „Kartoffelroder“/);
  assert.equal(dialogHost.querySelector("textarea"), null);
  await submitDialog();
  assert.deepEqual(calls, [{ interestId: 7 }]);
  assert.match(dialogHost.textContent, /keine neuen Quellen/);
  dismissDialog();
});

test("Quellen: Laden, Fehler und leerer Zustand", () => {
  const c = { actions: { loadSources() {} } };
  assert.match(sourcesView.render({ sources: { status: "loading", data: null, error: null } }, c).textContent, /Lade Quellen/);
  assert.match(sourcesView.render({ sources: { status: "error", data: null, error: { message: "weg" } } }, c).textContent, /Quellen nicht verfügbar: weg/);
  assert.match(sourcesView.render({ sources: ready({ items: [] }) }, c).textContent, /Noch keine Quelle/);
});

test("Projekte: Karte mit Steckbrief und Fußleiste, Notizen und Hinzufügen im Dialog", async () => {
  const calls = [];
  let addResult = "Der Ordner ist schon eingetragen.";
  const actions = {
    loadProjects() {}, pickProjectFolder: async () => "D:\\Code\\Neu",
    addProject: async (input) => { calls.push(["add", input]); return addResult; },
    saveProjectNotes: async (id, notes) => { calls.push(["notes", id, notes]); return null; },
    refreshBrief: (id) => calls.push(["refresh", id]), removeProject: (id, name) => calls.push(["remove", id, name]),
  };
  const project = {
    id: 4, name: "Mitschnitt", path: "C:\\Code\\Mitschnitt", enabled: true, notes: "Meine Notiz", briefStatus: "READY",
    briefUpdatedAt: "2026-12-08T05:00:00Z", brief: { purpose: "Podcast-App", stack: "C#, WPF", structure: "Core und App", openIssues: ["Tests"] },
  };
  const pending = { id: 5, name: "Neu", path: "D:\\Code\\Neu", enabled: true, notes: null, briefStatus: "PENDING", briefUpdatedAt: null, brief: null };
  const node = projectsView.render({ route: { tab: "projects", params: [] }, projects: ready({ items: [project, pending] }) }, { actions });
  const text = node.textContent;
  for (const expected of ["2 Projekte", "1 mit Steckbrief", "Mitschnitt", "Steckbrief aktuell", "Podcast-App", "C#, WPF", "Baustellen", "Tests", "Meine Notiz",
    "Steckbrief wird erstellt …"]) {
    assert.ok(text.includes(expected), expected);
  }
  // Je Karte dieselben drei Aktionen in der Fußleiste; das Notizfeld steht nicht mehr in der Karte.
  const feet = node.querySelectorAll("footer");
  assert.deepEqual(feet.map((foot) => foot.querySelectorAll("button").map((b) => b.attributes["data-action"])), [["notes", "refresh", "remove"], ["notes", "refresh", "remove"]]);
  assert.equal(node.querySelector("textarea"), null);
  feet[0].querySelector("button[data-action=refresh]").click();
  feet[0].querySelector("button[data-action=remove]").click();
  assert.deepEqual(calls, [["refresh", 4], ["remove", 4, "Mitschnitt"]]);

  feet[0].querySelector("button[data-action=notes]").click();
  assert.match(dialogHost.textContent, /Notizen zu Mitschnitt/);
  const notes = dialogHost.querySelector("textarea");
  assert.equal(notes.textContent, "Meine Notiz");
  notes.value = "Neue Notiz";
  await submitDialog();
  assert.deepEqual(calls.at(-1), ["notes", 4, "Neue Notiz"]);
  assert.ok(dialogHost.classList.contains("is-closing"));
  dismissDialog();

  node.querySelector("button[data-action=project-add]").click();
  assert.match(dialogHost.textContent, /Projekt hinzufügen/);
  await submitDialog();
  assert.match(dialogError().textContent, /Bitte einen Ordner angeben oder wählen/);
  dialogHost.querySelector("button[data-action=project-pick]").listeners.click[0]();
  await new Promise((resolve) => setTimeout(resolve, 0));
  const path = dialogHost.querySelector("input[id=project-path]");
  assert.equal(path.value, "D:\\Code\\Neu");
  dialogHost.querySelector("textarea").value = "Hinweis";
  await submitDialog();
  assert.deepEqual(calls.at(-1), ["add", { path: "D:\\Code\\Neu", notes: "Hinweis" }]);
  assert.match(dialogError().textContent, /schon eingetragen/);
  addResult = null;
  await submitDialog();
  assert.ok(dialogHost.classList.contains("is-closing"));
  dismissDialog();

  const empty = projectsView.render({ route: { tab: "projects", params: [] }, projects: ready({ items: [] }) }, { actions });
  assert.match(empty.textContent, /Noch kein Projekt/);
});

const interestItems = [
  { id: 1, name: "MCP-Server", description: "Model Context Protocol", predefined: true, selected: true, weight: 1.15, channelId: 1 },
  { id: 2, name: "Neue Modelle", description: null, predefined: true, selected: false, weight: 1, channelId: 1 },
  { id: 3, name: "Barrierefreiheit", description: "Screenreader", predefined: false, selected: false, weight: 0.5, channelId: 1 },
];
const channel = (extra) => ({ perspective: null, priority: "NORMAL", active: true, unsupplied: false, searchEnabled: false, suggestTotal: 0, suggestMissing: 0, ...extra });
const channels = [channel({ id: 1, name: "KI", perspective: "Modelle und Agenten" })];
const interestCtx = () => {
  const calls = [];
  const record = (name) => (...args) => { calls.push([name, ...args]); };
  const result = { save: null }; // Antwort der App auf saveInterest: Meldung oder null
  const actions = {
    loadInterests: record("load"),
    toggleInterest: (item, selected) => { calls.push(["toggle", item.id, selected]); return Promise.resolve(); },
    saveInterest: async (input) => { calls.push(["save", input]); return result.save; }, deleteInterest: record("delete"),
  };
  return { calls, result, ctx: { actions } };
};
const interestState = (extra = {}) => ({ route: { tab: "interests", params: [] }, interests: ready({ items: interestItems, channels }), ...extra });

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

test("Themen: Kanäle mit Kacheln, Quellenvorschlägen, Wichtigkeit und Kennzeichen", async () => {
  const { calls, ctx: c } = interestCtx();
  const call = (name) => (item, value) => calls.push([name, item.id, value]);
  Object.assign(c.actions, {
    adoptChannelSuggestions: call("suggest"), setChannelPriority: call("priority"), setChannelActive: call("active"), deleteChannel: call("delete"),
  });
  const list = [
    channel({ id: 1, name: "KI", perspective: "Modelle und Agenten", suggestTotal: 21, suggestMissing: 0 }),
    channel({ id: 2, name: "Hof", priority: "HIGH", active: false, unsupplied: true, suggestTotal: 6, suggestMissing: 6 }),
  ];
  const items = [
    interestItems[0], interestItems[1],
    { id: 4, name: "Landtechnik", description: "Traktoren", predefined: true, selected: true, weight: 1, channelId: 2 },
    { ...interestItems[2], channelId: 2 },
  ];
  const node = interestsView.render(interestState({ interests: ready({ items, channels: list }) }), c);
  const sections = node.querySelectorAll("section").filter((s) => "data-channel" in s.attributes);
  assert.equal(sections.length, 2);
  assert.match(sections[0].textContent, /KI · 1 von 2.*Modelle und Agenten/);
  assert.doesNotMatch(sections[0].textContent, /Pausiert|Unversorgt/);
  assert.match(sections[1].textContent, /Hof · 1 von 2PausiertUnversorgt.*Ohne Blickwinkel/);
  assert.match(sections[1].textContent, /Suchauftrag/);
  const by = (section, name) => section.querySelectorAll("button").find((b) => name in b.attributes);
  assert.match(by(sections[0], "data-channel-suggest").textContent, /Vorschläge übernommen/);
  assert.ok("disabled" in by(sections[0], "data-channel-suggest").attributes);
  by(sections[1], "data-channel-suggest").click();
  by(sections[0], "data-channel-active").click();
  by(sections[1], "data-channel-active").click();
  by(sections[1], "data-channel-delete").click();
  assert.deepEqual(calls, [["suggest", 2, undefined], ["active", 1, false], ["active", 2, true], ["delete", 2, undefined]]);
  const pressed = (s) => s.querySelectorAll("button").filter((b) => b.attributes["aria-pressed"] === "true").map((b) => b.textContent);
  assert.deepEqual(pressed(sections[1]), ["Wichtig"]);
  sections[0].querySelectorAll("button").find((b) => b.attributes["data-value"] === "LOW").click();
  assert.deepEqual(calls.at(-1), ["priority", 1, "LOW"]);

  by(sections[1], "data-interest-add").click();
  const select = dialogHost.querySelector("select");
  assert.deepEqual(select.querySelectorAll("option").map((o) => [o.textContent, "selected" in o.attributes]), [["KI", false], ["Hof", true]]);
  dialogHost.querySelector("input").value = "Kartoffelroder";
  dialogHost.querySelector("textarea").value = "";
  await submitDialog();
  assert.deepEqual(calls.at(-1), ["save", { id: null, channelId: 2, name: "Kartoffelroder", description: "" }]);
  dismissDialog();
});

test("Themen: Kanal anlegen aus Vorlage oder frei, bearbeiten mit Schwellen", async () => {
  const { calls, ctx: c } = interestCtx();
  Object.assign(c.actions, {
    fetchChannelTemplates: async () => [{ key: "agrar", name: "Landwirtschaft", exists: false }, { key: "ki", name: "KI", exists: true }],
    addChannel: async (input) => { calls.push(["add", input]); return null; },
    saveChannel: async (input) => { calls.push(["update", input]); return "Es gibt schon einen Kanal „Hof“."; },
  });
  const node = interestsView.render(interestState(), c);
  node.querySelector("button[data-action=channel-add]").click();
  await Promise.resolve();
  await Promise.resolve();
  const select = dialogHost.querySelector("select");
  assert.deepEqual(select.querySelectorAll("option").map((o) => o.textContent), ["Ohne Vorlage", "Landwirtschaft", "KI (schon angelegt)"]);
  await submitDialog();
  assert.match(dialogError().textContent, /Bitte einen Namen/);
  select.value = "agrar";
  await submitDialog();
  assert.deepEqual(calls, [["add", { name: "", perspective: null, templateKey: "agrar" }]]);
  dismissDialog();

  node.querySelectorAll("button").find((b) => "data-channel-edit" in b.attributes).click();
  await Promise.resolve();
  const [name, minScore, days, , briefs, search] = dialogHost.querySelectorAll("input");
  name.value = "Hof";
  minScore.value = "70";
  days.value = "";
  briefs.value = "0";
  dialogHost.querySelector("textarea").value = " Praxis ";
  search.listeners.change[0]({ target: { checked: true } });
  await submitDialog();
  assert.deepEqual(calls.at(-1), ["update", {
    id: 1, name: "Hof", perspective: "Praxis", searchEnabled: true, minScore: 70, freshnessDays: null, maxOverviewItems: null, maxBriefs: 0,
  }]);
  assert.match(dialogError().textContent, /schon einen Kanal/);
  dismissDialog();
});

test("Themen: in der Ersteinrichtung fehlen Verwaltung und Kennzeichen", () => {
  const { ctx: c } = interestCtx();
  const paused = [channel({ id: 1, name: "KI", active: false, unsupplied: true })];
  const node = interestsView.render(interestState({ interests: ready({ items: interestItems, channels: paused }) }), c, { setup: true });
  assert.doesNotMatch(node.textContent, /Pausiert|Unversorgt|Fortsetzen/);
  assert.ok(node.querySelector("button[data-action=channel-add]"));
});

test("Themen: eigene Themen bearbeiten im Dialog, löschen in der Liste, leerer Zustand", async () => {
  const { calls, ctx: c } = interestCtx();
  const node = interestsView.render(interestState(), c);
  const own = node.querySelectorAll("li");
  assert.equal(own.length, 1);
  assert.match(own[0].textContent, /Barrierefreiheit/);
  assert.match(own[0].textContent, /Aus/);
  const [edit, remove] = own[0].querySelectorAll("button").slice(-2);
  remove.click();
  assert.deepEqual(calls, [["delete", interestItems[2]]]);

  edit.click();
  assert.equal(dialogHost.open, true);
  assert.match(dialogHost.textContent, /Thema bearbeiten/);
  const input = dialogHost.querySelector("input");
  assert.equal(input.attributes.value, "Barrierefreiheit");
  assert.equal(dialogHost.querySelector("textarea").textContent, "Screenreader");
  input.value = "Zugänglichkeit";
  dialogHost.querySelector("textarea").value = "x";
  await submitDialog();
  assert.deepEqual(calls.at(-1), ["save", { id: 3, channelId: 1, name: "Zugänglichkeit", description: "x" }]);
  assert.ok(dialogHost.classList.contains("is-closing"));
  dismissDialog();

  const empty = interestsView.render(interestState({ interests: ready({ items: [], channels: [] }) }), c);
  assert.match(empty.textContent, /Noch kein Kanal/);
  const bare = interestsView.render(interestState({ interests: ready({ items: [], channels }) }), c);
  assert.match(bare.textContent, /Noch keine Themen/);
});

test("Themen: Dialog zum Anlegen prüft den Namen, zeigt die Ablehnung der App und behält die Eingaben", async () => {
  const { calls, result, ctx: c } = interestCtx();
  const node = interestsView.render(interestState(), c);
  assert.equal(node.querySelector("form"), null);
  node.querySelectorAll("button").find((b) => "data-interest-add" in b.attributes).click();
  assert.match(dialogHost.textContent, /Eigenes Thema anlegen/);
  const input = dialogHost.querySelector("input");

  input.value = "  ";
  await submitDialog();
  assert.match(dialogError().textContent, /Bitte einen Namen angeben/);
  assert.equal(calls.length, 0);

  result.save = "Es gibt schon ein Thema „MCP-Server“.";
  input.value = "MCP-Server";
  dialogHost.querySelector("textarea").value = "x";
  await submitDialog();
  assert.deepEqual(calls, [["save", { id: null, channelId: 1, name: "MCP-Server", description: "x" }]]);
  assert.match(dialogError().textContent, /Es gibt schon ein Thema/);
  assert.equal(dialogError().attributes.hidden, undefined);
  assert.equal(dialogHost.open, true);
  assert.equal(input.value, "MCP-Server");

  result.save = null;
  input.value = "Neu";
  await submitDialog();
  assert.deepEqual(calls.at(-1), ["save", { id: null, channelId: 1, name: "Neu", description: "x" }]);
  assert.ok(dialogHost.classList.contains("is-closing"));
  dismissDialog();
  assert.equal(dialogHost.open, false);
  assert.equal(dialogHost.querySelector("form"), null);
});

test("Themen: Laden, Fehler und Neuzeichnen-Schlüssel", () => {
  const { ctx: c } = interestCtx();
  assert.match(interestsView.render({ interests: { status: "loading", data: null } }, c).textContent, /Lade Themen/);
  const failed = interestsView.render({ interests: { status: "error", data: null, error: { message: "kaputt" } } }, c);
  assert.match(failed.textContent, /Themen nicht verfügbar: kaputt/);
  assert.deepEqual(interestsView.keys(), ["interests"]);
});

const onboardingData = {
  completed: false, minInterests: 3, selectedInterests: 1, claudeProfile: "standard", projects: 0, speechProvider: "elevenlabs",
  elevenLabsConfigured: false, outputFolder: null, sources: [{ type: "HN_STORIES", total: 1, enabled: 1, labels: ["Hacker News"] }],
};
const wizardOf = (extra = {}) => ({ step: 0, profile: "standard", check: null, checking: false, speechProvider: "windows", outputFolder: null, busy: false, error: null, ...extra });
const onboardingState = (wizard, extra = {}) => ({
  onboarding: wizard, onboardingState: ready(onboardingData), interests: ready({ items: interestItems, channels }), interestForm: null,
  claudeProfiles: ready({ items: [{ key: "standard", label: "Standard-Anmeldung", isStandard: true }, { key: "privat", label: "privat", isStandard: false }], selected: "standard" }),
  voices: ready({ windows: [{ id: "v1", name: "Microsoft Katja", language: "de-DE" }], elevenLabsConfigured: false }),
  ...extra,
});
const onboardingCtx = () => {
  const calls = [];
  const record = (name) => (...args) => { calls.push([name, ...args]); };
  const actions = {
    ...interestCtx().ctx.actions, loadOnboarding: record("load"), setWizard: record("set"), checkClaude: record("check"),
    pickOutputFolder: record("pick"), completeOnboarding: record("complete"), goToStep: record("goto"),
    adoptOnboardingSources: record("adopt"), loadSuggestions: record("suggestions"),
  };
  return { calls, ctx: { actions, drafts: { elevenLabsKey: "" } } };
};
const button = (node, action) => node.querySelector(`button[data-action=${action}]`);

test("Ersteinrichtung: Claude-Konto wählen, prüfen und Fehler mit Anleitung", () => {
  const { calls, ctx: c } = onboardingCtx();
  let node = onboardingView.render(onboardingState(wizardOf()), c);
  assert.match(node.textContent, /01Claude-Konto wählen und prüfen/);
  // Schrittleiste: sechs nummerierte Zeilen, die erste ist die aktuelle; kein Material Icon in der Leiste.
  const steps = node.querySelectorAll("li");
  assert.deepEqual(steps.map((li) => li.attributes.class), ["wizard__step is-current", ...Array(5).fill("wizard__step is-todo")]);
  assert.equal(steps[0].attributes["aria-current"], "step");
  assert.match(steps[1].textContent, /02Themen/);
  assert.equal(node.querySelector("aside").querySelectorAll("span[class=material-icons]").length, 0);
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
  assert.deepEqual(calls.at(-1), ["goto", 1]);
});

test("Ersteinrichtung: Themen erst ab drei ausgewählten weiter", () => {
  const { ctx: c } = onboardingCtx();
  let node = onboardingView.render(onboardingState(wizardOf({ step: 1 })), c);
  assert.match(node.textContent, /Wähle mindestens 3 Themen/);
  assert.match(node.textContent, /1 von 3 ausgewählt/);
  assert.match(node.textContent, /Noch 2 Themen auswählen/);
  assert.equal(node.querySelectorAll("button[role=switch]").length, 3);
  assert.equal(button(node, "onboarding-next").attributes.disabled, "");

  const all = interestItems.map((item) => ({ ...item, selected: true }));
  node = onboardingView.render(onboardingState(wizardOf({ step: 1 }), { interests: ready({ items: all, channels }) }), c);
  assert.equal(button(node, "onboarding-next").attributes.disabled, undefined);
});

const suggestionItems = [
  { type: "REDDIT", value: "LocalLLaMA", label: "r/LocalLLaMA", channelIds: [1], tiles: ["Lokale Modelle"], access: "free", reason: "lokal", checked: true, isShowcaseSource: false, exists: false },
  { type: "FEED", value: "https://paid.example/feed", label: "Bezahlt", channelIds: [1], tiles: ["Lokale Modelle"], access: "paid", reason: "teuer", checked: false, isShowcaseSource: false, exists: false },
  { type: "HN_STORIES", value: "100", label: "Hacker News", channelIds: [1], tiles: [], access: "free", reason: "allgemein", checked: true, isShowcaseSource: false, exists: true },
];

test("Ersteinrichtung: Quellen wählen aus den Vorschlägen zu den Themen", () => {
  const { calls, ctx: c } = onboardingCtx();
  let node = onboardingView.render(onboardingState(wizardOf({ step: 2 }), { sourceSuggestions: { status: "loading", data: null } }), c);
  assert.match(node.textContent, /Quellen wählen/);
  assert.match(node.textContent, /Lade Vorschläge/);
  assert.equal(button(node, "onboarding-next").attributes.disabled, "");

  node = onboardingView.render(onboardingState(wizardOf({ step: 2 }), { sourceSuggestions: ready({ items: suggestionItems }) }), c);
  assert.match(node.textContent, /Schon eingetragen/);
  assert.match(node.textContent, /3 Vorschläge, davon 1 schon eingetragen · 1 angehakt/);
  assert.match(node.textContent, /Lokale Modelle/);
  assert.match(node.textContent, /Allgemein/);
  assert.match(node.textContent, /kostenpflichtig/);
  assert.match(node.textContent, /ungeprüft/);
  assert.match(node.textContent, /schon da/);
  const boxes = node.querySelectorAll("input[type=checkbox]");
  assert.equal(boxes.length, 2); // die vorhandene Quelle ist nicht anwählbar
  assert.equal(boxes[0].attributes.checked, "");
  assert.equal(boxes[1].attributes.checked, undefined);
  boxes[1].listeners.change[0]({ target: { checked: true } });
  assert.equal(calls.at(-1)[0], "set");
  assert.equal(calls.at(-1)[1].picks.length, 2);
  button(node, "onboarding-next").click();
  assert.deepEqual(calls.at(-1), ["adopt", 2]);

  node = onboardingView.render(onboardingState(wizardOf({ step: 2 }), { sourceSuggestions: ready({ items: [] }) }), c);
  assert.match(node.textContent, /kennt der Katalog keine Quellen/);
});

test("Ersteinrichtung: Projekte und Stimmen", () => {
  const { calls, ctx: c } = onboardingCtx();
  const sources = onboardingView.render(onboardingState(wizardOf({ step: 2 }), { sourceSuggestions: ready({ items: [] }) }), c);
  // Erledigte Schritte tragen einen Haken und führen zurück.
  const done = sources.querySelectorAll("button[data-action=onboarding-goto]");
  assert.equal(done.length, 2);
  assert.equal(done[0].querySelectorAll("use")[0].attributes.href, "#i-check");
  done[0].click();
  assert.deepEqual(calls, [["goto", 0]]);
  const projects = onboardingView.render(onboardingState(wizardOf({ step: 3 })), c);
  assert.match(projects.textContent, /04Projekteoptional/);
  assert.match(projects.textContent, /Noch keine Projekte/);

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

test("Tipps: Kacheln mit Zustand, Grund und Folgenlink; Löschen nur für offene; Einreichen im Dialog", async () => {
  const deleted = [], added = [];
  let addResult = "Diesen Tipp gibt es schon.";
  const c = { actions: { loadTips() {}, addTip: async (input) => { added.push(input); return addResult; }, deleteTip: (item) => deleted.push(item.id) } };
  const items = [
    { id: 3, url: "https://example.com/neu", note: "schau", status: "OPEN", createdAt: "2026-12-08T05:00:00Z" },
    { id: 2, url: "https://example.com/gut", status: "TAKEN", episodeId: 9, createdAt: "2026-12-07T05:00:00Z" },
    { id: 1, url: "https://example.com/weg", status: "REJECTED", reason: "keine belegte Aussage.", createdAt: "2026-12-06T05:00:00Z" },
  ];
  const node = tipsView.render({ tips: ready({ items }) }, c);
  assert.match(node.textContent, /1 offen1 übernommen1 abgelehnt/);
  const cards = node.querySelectorAll("article");
  assert.deepEqual(cards.map((card) => card.attributes.class), ["card tip-card tip-card--open", "card tip-card tip-card--taken", "card tip-card tip-card--rejected"]);
  assert.match(cards[0].textContent, /Offen.*example\.com\/neuschau/);
  assert.match(cards[1].textContent, /Übernommen/);
  assert.match(cards[2].textContent, /Grund: keine belegte Aussage\./);
  assert.deepEqual(links(cards[1]), ["#/episodes/9"]);
  const removeButtons = node.querySelectorAll("button").filter((b) => /Löschen/.test(b.textContent));
  assert.equal(removeButtons.length, 1);
  removeButtons[0].click();
  assert.deepEqual(deleted, [3]);

  // Einreichen: die Adresse wird im Dialog geprüft; eine Ablehnung der App bleibt mit den Eingaben stehen.
  assert.equal(node.querySelector("form"), null);
  node.querySelector("button[data-action=tip-add]").click();
  assert.match(dialogHost.textContent, /Tipp einreichen/);
  const url = dialogHost.querySelector("input[id=tip-url]");
  url.value = "kein-link";
  await submitDialog();
  assert.match(dialogError().textContent, /http:\/\/ oder https:\/\//);
  assert.equal(added.length, 0);
  url.value = "https://example.com/doppelt";
  dialogHost.querySelector("textarea").value = "schau";
  await submitDialog();
  assert.deepEqual(added, [{ url: "https://example.com/doppelt", note: "schau" }]);
  assert.match(dialogError().textContent, /Diesen Tipp gibt es schon/);
  addResult = null;
  await submitDialog();
  assert.ok(dialogHost.classList.contains("is-closing"));
  dismissDialog();

  const empty = tipsView.render({ tips: ready({ items: [] }) }, c);
  assert.match(empty.textContent, /Noch keine Tipps/);
  assert.match(tipsView.render({ tips: { status: "loading", data: null } }, c).textContent, /Lade Tipps/);
  assert.deepEqual(tipsView.keys(), ["tips"]);
});
