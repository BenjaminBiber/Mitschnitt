// Einstieg der Oberfläche: Kopfzeile, Reiter, Router, Bridge und Ansichten. Bereiche ohne Ansicht zeigen einen Platzhalter.
import { createBridge, webviewTransport } from "./bridge.js";
import { createRouter, TABS, buildRoute } from "./router.js";
import { createStore, idle, loadInto } from "./state.js";
import { el, icon, emptyState, loadingState, errorState } from "./ui.js";
import { applyFinished, applyProgress } from "./run-status.js";
import { withoutEpisode } from "./episode-format.js";
import { createPlayerCache } from "./player.js";
import { renderHeader } from "./views/header.js";
import { overviewView } from "./views/overview.js";
import { episodesView } from "./views/episodes.js";
import { sourcesView } from "./views/sources.js";
import { withSource, withoutSource } from "./source-format.js";

const VIEWS = { overview: overviewView, episodes: episodesView, sources: sourcesView };
const NOTICE_MS = 6000;

const bridge = createBridge(webviewTransport(window));
const store = createStore({
  route: null, version: idle(), status: idle(), starting: false, notice: null, episodes: idle(), episode: idle(), run: idle(), sources: idle(),
});

const tabsNav = document.getElementById("tabs");
const main = document.getElementById("view");
const versionLabel = document.getElementById("app-version");
const header = { statusNode: document.getElementById("header-status"), actionsNode: document.getElementById("header-actions") };

let noticeTimer = null;
function notify(kind, text) {
  clearTimeout(noticeTimer);
  store.set({ notice: { kind, text } });
  noticeTimer = setTimeout(() => store.set({ notice: null }), NOTICE_MS);
}

const actions = {
  loadStatus: () => loadInto(store, "status", () => bridge.request("status.get")),
  loadEpisodes: () => loadInto(store, "episodes", () => bridge.request("episodes.list")),
  loadEpisode: (id) => loadInto(store, "episode", () => bridge.request("episodes.get", { id })),
  loadRun: (id) => loadInto(store, "run", () => bridge.request("runs.get", { id })),

  async startRun() {
    if (store.get().starting) return;
    store.set({ starting: true });
    try {
      await bridge.request("run.start");
      notify("running", "Lauf gestartet – der Fortschritt steht hier oben.");
    } catch (error) {
      notify("error", error.code === "CONFLICT" ? "Es läuft bereits ein Lauf – kein zweiter gestartet." : `Lauf nicht gestartet: ${error.message}`);
    } finally {
      store.set({ starting: false });
      actions.loadStatus();
    }
  },

  async deleteEpisode(id, title) {
    if (!window.confirm(`Folge „${title}“ aus dem Archiv löschen? Die Kopie im Ausgabeordner bleibt erhalten.`)) return;
    try {
      await bridge.request("episodes.delete", { id });
      players.forget(id);
      store.set((s) => ({ episodes: { ...s.episodes, data: withoutEpisode(s.episodes.data, id) } }));
      notify("idle", `Folge „${title}“ gelöscht.`);
      router.navigate(buildRoute("episodes"));
      actions.loadStatus();
    } catch (error) {
      notify("error", `Löschen fehlgeschlagen: ${error.message}`);
    }
  },

  loadSources: () => loadInto(store, "sources", () => bridge.request("sources.list")),

  /** Legt eine Quelle an; gibt bei Ablehnung die Meldung für das Formular zurück, sonst null. */
  async addSource(input) {
    try {
      const source = await bridge.request("sources.add", input);
      store.set((s) => ({ sources: { ...s.sources, data: withSource(s.sources.data, source) } }));
      notify("idle", "Quelle hinzugefügt – sie wird beim nächsten Lauf abgerufen.");
      return null;
    } catch (error) {
      return error.message;
    }
  },

  async toggleSource(id, enabled) {
    try {
      const source = await bridge.request("sources.toggle", { id, enabled });
      store.set((s) => ({ sources: { ...s.sources, data: withSource(s.sources.data, source) } }));
    } catch (error) {
      notify("error", `Umschalten fehlgeschlagen: ${error.message}`);
    }
  },

  async deleteSource(id, name) {
    if (!window.confirm(`Quelle „${name}“ löschen? Bisherige Fundstücke bleiben erhalten.`)) return;
    try {
      await bridge.request("sources.delete", { id });
      store.set((s) => ({ sources: { ...s.sources, data: withoutSource(s.sources.data, id) } }));
      notify("idle", `Quelle „${name}“ gelöscht.`);
    } catch (error) {
      notify("error", `Löschen fehlgeschlagen: ${error.message}`);
    }
  },

  async openFolder(id) {
    try {
      await bridge.request("episodes.openFolder", { id });
    } catch (error) {
      notify("error", `Ordner nicht geöffnet: ${error.message}`);
    }
  },
};

const players = createPlayerCache();
const ctx = { bridge, store, actions, players };

for (const tab of TABS) {
  tabsNav.append(el("a", { class: "tab", href: buildRoute(tab.id), "data-tab": tab.id }, icon(tab.icon), el("span", {}, tab.label)));
}

const router = createRouter(window, (route) => {
  store.set({ route });
  VIEWS[route.tab]?.enter(ctx, route);
});

bridge.on("navigate", (payload) => payload?.route && router.navigate(payload.route));
bridge.on("run.progress", (payload) => {
  const status = store.get().status;
  if (status.data) store.set({ status: { ...status, data: applyProgress(status.data, payload) } });
  else actions.loadStatus();
});
bridge.on("run.finished", (payload) => {
  const state = store.get();
  if (state.status.data) store.set({ status: { ...state.status, data: applyFinished(state.status.data, payload) } });
  // Neue Folge, Hinweise und Schritte nachladen, soweit sichtbar.
  actions.loadStatus();
  if (state.route?.tab === "episodes" && state.route.params.length === 0) actions.loadEpisodes();
  if (state.route?.tab === "overview" && state.run.data?.id === payload?.runId) actions.loadRun(payload.runId);
});

let rendered = { key: null, deps: [] };

function render(state) {
  const route = state.route;
  if (!route) return;
  renderHeader(state, ctx, header);
  for (const link of tabsNav.querySelectorAll(".tab")) {
    const active = link.dataset.tab === route.tab;
    link.classList.toggle("tab--active", active);
    if (active) link.setAttribute("aria-current", "page");
    else link.removeAttribute("aria-current");
  }

  const version = state.version;
  versionLabel.textContent = version.status === "ready" ? `Version ${version.data.version}` : "";

  // Die Ansicht wird nur neu gezeichnet, wenn sich ihre Daten geändert haben; so laufen Player und Fokus weiter.
  const view = VIEWS[route.tab];
  const key = [route.tab, ...route.params].join("/");
  const deps = view ? view.keys(route).map((name) => state[name]) : [version];
  if (rendered.key === key && deps.length === rendered.deps.length && deps.every((dep, i) => dep === rendered.deps[i])) return;
  rendered = { key, deps };

  const tab = TABS.find((t) => t.id === route.tab);
  main.replaceChildren(el("h1", { class: "view__title" }, tab.label), view ? view.render(state, ctx) : placeholder(version));
}

function placeholder(version) {
  if (version.status === "loading" || version.status === "idle") return loadingState("Verbinde mit der App …");
  if (version.status === "error") {
    return errorState(`Keine Verbindung zur App: ${version.error.message}`, { label: "Erneut versuchen", run: loadVersion });
  }
  return emptyState("Dieser Bereich ist noch leer.");
}

function loadVersion() {
  return loadInto(store, "version", () => bridge.request("app.version"));
}

store.subscribe(render);
router.start();
loadVersion();
if (store.get().status.status === "idle") actions.loadStatus();
