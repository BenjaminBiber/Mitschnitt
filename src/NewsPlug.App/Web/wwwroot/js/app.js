// Einstieg der Oberfläche: Kopfzeile, Reiter, Router, Bridge und Ansichten. Bereiche ohne Ansicht zeigen einen Platzhalter.
import { createBridge, webviewTransport } from "./bridge.js";
import { createRouter, TABS, buildRoute } from "./router.js";
import { createStore, idle, loadInto } from "./state.js";
import { el, icon, emptyState, loadingState, errorState } from "./ui.js";
import { applyFinished, applyProgress } from "./run-status.js";
import { withoutEpisode } from "./episode-format.js";
import { withInterest, withoutInterest } from "./interest-format.js";
import { createPlayerCache } from "./player.js";
import { renderHeader } from "./views/header.js";
import { overviewView } from "./views/overview.js";
import { episodesView } from "./views/episodes.js";
import { interestsView } from "./views/interests.js";
import { onboardingView } from "./views/onboarding.js";
import { completePayload, initialWizard } from "./onboarding-format.js";

const VIEWS = { overview: overviewView, episodes: episodesView, interests: interestsView };
const NOTICE_MS = 6000;

const bridge = createBridge(webviewTransport(window));
const store = createStore({
  route: null, version: idle(), status: idle(), starting: false, notice: null, episodes: idle(), episode: idle(), run: idle(),
  interests: idle(), interestForm: null,
  onboarding: null, onboardingState: idle(), claudeProfiles: idle(), voices: idle(),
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
  loadInterests: () => loadInto(store, "interests", () => bridge.request("interests.list")),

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

  async openFolder(id) {
    try {
      await bridge.request("episodes.openFolder", { id });
    } catch (error) {
      notify("error", `Ordner nicht geöffnet: ${error.message}`);
    }
  },

  openInterestForm: (id) => store.set({ interestForm: { id, draft: draftOf(id), busy: false, error: null } }),
  closeInterestForm: () => store.get().interestForm && store.set({ interestForm: null }),

  async toggleInterest(item, selected) {
    try {
      const { item: updated } = await bridge.request("interests.toggle", { id: item.id, selected });
      replaceInterest(updated);
    } catch (error) {
      notify("error", `Thema nicht geändert: ${error.message}`);
      if (error.code === "NOT_FOUND") actions.loadInterests();
    }
  },

  async saveInterest({ id, name, description }) {
    const form = store.get().interestForm;
    if (!form || form.busy) return;
    store.set({ interestForm: { ...form, draft: { name, description }, busy: true, error: null } });
    try {
      const { item } = await bridge.request(id === null ? "interests.add" : "interests.update", id === null ? { name, description } : { id, name, description });
      store.set({ interestForm: null });
      replaceInterest(item);
      notify("idle", id === null ? `Thema „${item.name}“ angelegt.` : `Thema „${item.name}“ gespeichert.`);
    } catch (error) {
      const current = store.get().interestForm;
      if (current) store.set({ interestForm: { ...current, busy: false, error: error.message } });
      if (error.code === "NOT_FOUND") actions.loadInterests();
    }
  },

  async loadOnboarding() {
    actions.closeInterestForm();
    actions.loadInterests();
    loadInto(store, "claudeProfiles", () => bridge.request("claude.profiles"));
    loadInto(store, "voices", () => bridge.request("speech.voices"));
    const data = await loadInto(store, "onboardingState", () => bridge.request("onboarding.state"));
    if (data && !store.get().onboarding) store.set({ onboarding: initialWizard(data) });
  },

  setWizard: (patch) => store.get().onboarding && store.set((s) => ({ onboarding: { ...s.onboarding, ...patch } })),

  async checkClaude() {
    const wizard = store.get().onboarding;
    if (!wizard || wizard.checking) return;
    const profile = wizard.profile;
    actions.setWizard({ checking: true, check: null, error: null });
    try {
      const check = await bridge.request("claude.check", { profile });
      actions.setWizard({ checking: false, check });
    } catch (error) {
      actions.setWizard({ checking: false, check: { ok: false, profile, message: `Prüfung nicht möglich: ${error.message}` } });
    }
  },

  async pickOutputFolder() {
    try {
      const { path } = await bridge.request("outputFolder.pick");
      if (path) actions.setWizard({ outputFolder: path, error: null });
    } catch (error) {
      actions.setWizard({ error: `Ordnerdialog nicht geöffnet: ${error.message}` });
    }
  },

  async completeOnboarding() {
    const wizard = store.get().onboarding;
    if (!wizard || wizard.busy) return;
    actions.setWizard({ busy: true, error: null });
    try {
      const data = await bridge.request("onboarding.complete", completePayload(wizard, drafts.elevenLabsKey));
      drafts.elevenLabsKey = "";
      store.set({ onboarding: null, onboardingState: { status: "ready", data, error: null } });
      notify("idle", "Einrichtung abgeschlossen – du kannst jetzt die erste Folge erzeugen.");
      await actions.loadStatus();
    } catch (error) {
      actions.setWizard({ busy: false, error: error.message });
      if (error.code === "VALIDATION") actions.loadInterests();
    }
  },

  async deleteInterest(item) {
    if (!window.confirm(`Thema „${item.name}“ löschen?`)) return;
    try {
      await bridge.request("interests.delete", { id: item.id });
      store.set((s) => ({ interests: { ...s.interests, data: withoutInterest(s.interests.data, item.id) } }));
      if (store.get().interestForm?.id === item.id) actions.closeInterestForm();
      notify("idle", `Thema „${item.name}“ gelöscht.`);
    } catch (error) {
      notify("error", `Löschen fehlgeschlagen: ${error.message}`);
      if (error.code === "NOT_FOUND") actions.loadInterests();
    }
  },
};

const draftOf = (id) => {
  const item = store.get().interests.data?.items.find((entry) => entry.id === id);
  return { name: item?.name ?? "", description: item?.description ?? "" };
};
const replaceInterest = (item) => store.set((s) => ({ interests: { ...s.interests, data: withInterest(s.interests.data, item) } }));

const players = createPlayerCache();
// Eingaben, die beim Tippen nicht neu zeichnen sollen (Schlüssel der Ersteinrichtung); er geht nur Richtung Host.
const drafts = { elevenLabsKey: "" };
const ctx = { bridge, store, actions, players, drafts };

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
let onboarding = false;

function render(state) {
  const route = state.route;
  if (!route) return;
  renderHeader(state, ctx, header);

  // Bis die Ersteinrichtung abgeschlossen ist, zeigt die App nur den Assistenten.
  const needsOnboarding = state.status.data?.onboardingCompleted === false;
  if (needsOnboarding !== onboarding) {
    onboarding = needsOnboarding;
    tabsNav.hidden = needsOnboarding;
    rendered = { key: null, deps: [] };
    if (needsOnboarding) onboardingView.enter(ctx);
    else VIEWS[route.tab]?.enter(ctx, route);
  }
  if (needsOnboarding) {
    const deps = onboardingView.keys().map((name) => state[name]);
    if (rendered.key === "onboarding" && deps.every((dep, i) => dep === rendered.deps[i])) return;
    rendered = { key: "onboarding", deps };
    main.replaceChildren(el("h1", { class: "view__title" }, "Ersteinrichtung"), onboardingView.render(state, ctx));
    return;
  }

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
