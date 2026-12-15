// Einstieg der Oberfläche: Kopfleiste mit Bereichen, Statuszeile, Router, Bridge und Ansichten. Bereiche ohne Ansicht zeigen einen Platzhalter.
import { createBridge, selectTransport } from "./bridge.js";
import { createRouter, TABS, buildRoute } from "./router.js";
import { createStore, idle, loadInto } from "./state.js";
import { el, emptyState, loadingState, errorState } from "./ui.js";
import { applyFinished, applyProgress } from "./run-status.js";
import { withoutEpisode, withTopicRating } from "./episode-format.js";
import { deleteChannelMessage, withChannel, withInterest, withoutInterest } from "./interest-format.js";
import { createPlayerCache } from "./player.js";
import { confirmDialog, dismissDialog } from "./dialog.js";
import { closeLightbox } from "./lightbox.js";
import { enhance } from "./motion.js";
import { setMaterialMode, setTape3dMode } from "./tape-art.js";
import { renderHeader } from "./views/header.js";
import { overviewView } from "./views/overview.js";
import { digestView } from "./views/digest.js";
import { digestActivity, withItemRating, withItemTipped } from "./digest-format.js";
import { episodesView } from "./views/episodes.js";
import { usageView } from "./views/usage.js";
import { warningAffects, warningText } from "./usage-format.js";
import { projectsView } from "./views/projects.js";
import { withProject, withoutProject } from "./project-format.js";
import { interestsView } from "./views/interests.js";
import { onboardingView } from "./views/onboarding.js";
import { ONBOARDING_STEPS, completePayload, initialWizard } from "./onboarding-format.js";
import { addAllPayload, addManyPayload, addedMessage, initialPicks } from "./suggestion-format.js";
import { sourcesView } from "./views/sources.js";
import { withSource, withoutSource } from "./source-format.js";
import { blockLabel, withBlock, withoutBlock } from "./blocklist-format.js";
import { settingsView } from "./views/settings.js";
import { tipsView } from "./views/tips.js";
import { tipUrlError, withTip, withoutTip } from "./tip-format.js";

const VIEWS = {
  overview: overviewView, digest: digestView, episodes: episodesView, projects: projectsView, interests: interestsView, sources: sourcesView, usage: usageView,
  settings: settingsView, tips: tipsView,
};
const NOTICE_MS = 6000;

const bridge = createBridge(selectTransport(window));
const store = createStore({
  route: null, version: idle(), status: idle(), starting: false, notice: null, episodes: idle(), episode: idle(), run: idle(),
  digest: idle(), digestActivity: "idle", digestStarting: false,
  projects: idle(),
  interests: idle(), sources: idle(), coverage: idle(), sourceSuggestions: idle(), blocks: idle(),
  tips: idle(),
  usage: idle(), update: idle(),
  settings: idle(), settingsDraft: null, settingsSave: null, settingsMessage: null, secrets: idle(), pronunciations: idle(),
  preview: null, previewText: null, claudeCheck: null, folderPick: null,
  // claudeProfiles startet mit null: Einstellungen laden nur, solange nichts geladen ist; der Assistent lädt über loadInto.
  onboarding: null, onboardingState: idle(), claudeProfiles: null, voices: idle(), elevenVoices: idle(),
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

/** Lädt die Abdeckung neu, solange die Quellen-Ansicht offen ist; sonst holt sie sie beim Öffnen. */
function refreshCoverage() {
  if (store.get().route?.tab === "sources") actions.loadCoverage();
}

/** Nach einer neuen Sperre: Liste ergänzen, Quellen neu laden (Markierung „gesperrt“) und melden. */
function afterBlock(block) {
  store.set((s) => ({ blocks: { ...s.blocks, data: s.blocks.data ? withBlock(s.blocks.data, block) : s.blocks.data } }));
  if (store.get().sources?.data) actions.loadSources();
  refreshCoverage();
  if (store.get().sourceSuggestions?.data) actions.loadSuggestions(); // Gesperrtes wird nicht mehr vorgeschlagen
  notify("idle", `${blockLabel(block)} gesperrt – Läufe überspringen alles, was darauf verweist.`);
}

/** Ändert einen Kanal und übernimmt die Antwort in die Liste; bei Fehler Meldung und frischer Stand. */
async function changeChannel(type, payload, failure) {
  try {
    replaceChannel((await bridge.request(type, payload)).item);
  } catch (error) {
    notify("error", `${failure}: ${error.message}`);
    actions.loadInterests();
  }
}

const actions = {
  /** Kurze Meldung in der Kopfzeile (für Ansichten). */
  notify: (kind, text) => notify(kind, text),
  loadStatus: () => loadInto(store, "status", () => bridge.request("status.get")),
  loadEpisodes: () => loadInto(store, "episodes", () => bridge.request("episodes.list")),
  loadEpisode: (id) => loadInto(store, "episode", () => bridge.request("episodes.get", { id })),
  loadRun: (id) => loadInto(store, "run", () => bridge.request("runs.get", { id })),
  loadUsage: (month) => loadInto(store, "usage", () => bridge.request("usage.month", month ? { month } : undefined)),
  loadInterests: () => loadInto(store, "interests", () => bridge.request("interests.list")),
  loadTips: () => loadInto(store, "tips", () => bridge.request("tips.list")),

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

  loadDigest: () => loadInto(store, "digest", () => bridge.request("overview.get")),

  /** Startet einen Überblicks-Lauf von Hand. */
  async startDigest() {
    if (store.get().digestStarting) return;
    store.set({ digestStarting: true });
    try {
      await bridge.request("overview.start");
      notify("running", "Überblick wird aktualisiert – der Fortschritt steht hier unten.");
    } catch (error) {
      notify("error", error.code === "CONFLICT" ? error.message : `Überblick nicht gestartet: ${error.message}`);
    } finally {
      store.set({ digestStarting: false });
      actions.loadStatus();
    }
  },

  /** Bewertet eine Meldung im Überblick ("UP", "DOWN" oder null), zu "DOWN" mit freiwilligem Grund. */
  async rateItem(candidateId, channelId, value, reason = null) {
    try {
      const saved = await bridge.request("overview.rate", { candidateId, channelId, value, reason });
      store.set((s) => ({ digest: { ...s.digest, data: withItemRating(s.digest.data, candidateId, saved.rating, saved.ratingReason) } }));
      if (reason) notify("idle", "Grund gespeichert. Er gilt ab dem nächsten Lauf.");
    } catch (error) {
      notify("error", `Bewertung nicht gespeichert: ${error.message}`);
      if (error.code === "NOT_FOUND") actions.loadDigest();
    }
  },

  /** Merkt eine Meldung als Tipp für die nächste Folge vor. */
  async tipItem(candidateId) {
    try {
      const { item } = await bridge.request("overview.tip", { candidateId });
      store.set((s) => ({
        digest: { ...s.digest, data: withItemTipped(s.digest.data, candidateId) },
        tips: s.tips.data ? { ...s.tips, data: withTip(s.tips.data, item) } : s.tips,
      }));
      notify("idle", "Vorgemerkt – die Meldung kommt als Tipp in die nächste Folge.");
    } catch (error) {
      if (error.code === "CONFLICT") store.set((s) => ({ digest: { ...s.digest, data: withItemTipped(s.digest.data, candidateId) } }));
      notify("error", error.code === "CONFLICT" ? error.message : `Nicht vorgemerkt: ${error.message}`);
    }
  },

  async retryRun() {
    if (store.get().starting) return;
    store.set({ starting: true });
    try {
      const result = await bridge.request("run.retry");
      notify("running", result?.result === "resumed" ? "Lauf wird jetzt fortgesetzt." : "Neuer Lauf gestartet – der Fortschritt steht hier oben.");
    } catch (error) {
      notify("error", error.code === "CONFLICT" ? error.message : `Lauf nicht angestoßen: ${error.message}`);
    } finally {
      store.set({ starting: false });
      actions.loadStatus();
    }
  },

  async deleteEpisode(id, title) {
    if (!(await confirmDialog({
      title: "Folge löschen", message: `„${title}“ aus dem Archiv löschen? Die Kopie im Ausgabeordner bleibt erhalten.`,
      confirmLabel: "Löschen", confirmIcon: "delete", danger: true,
    }))) return;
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

  /** Speichert die Bewertung eines Themas ("UP", "DOWN" oder null), zu "DOWN" mit freiwilligem Grund; die letzte gilt. */
  async rateTopic(topicId, rating, reason = null) {
    try {
      const saved = await bridge.request("ratings.set", { episodeTopicId: topicId, value: rating, reason });
      store.set((s) => ({ episode: { ...s.episode, data: withTopicRating(s.episode.data, topicId, saved.rating, saved.ratingReason) } }));
      if (reason) notify("idle", "Grund gespeichert. Er gilt ab dem nächsten Lauf.");
    } catch (error) {
      notify("error", `Bewertung nicht gespeichert: ${error.message}`);
    }
  },

  loadSources: () => loadInto(store, "sources", () => bridge.request("sources.list")),

  /**
   * Legt eine Quelle an; gibt bei Ablehnung die Meldung für das Formular zurück, sonst null. Ist sie gesperrt (BLOCKED),
   * fragt sie, ob die Sperre aufgehoben werden soll, und legt sie dann mit unblock an.
   */
  async addSource(input) {
    try {
      let source;
      try {
        source = await bridge.request("sources.add", input);
      } catch (error) {
        if (error.code !== "BLOCKED" || !(await confirmDialog({
          title: "Quelle ist gesperrt", message: `${error.message} Sperre aufheben und Quelle anlegen?`,
          confirmLabel: "Sperre aufheben und anlegen", confirmIcon: "add",
        }))) throw error;
        source = await bridge.request("sources.add", { ...input, unblock: true });
        if (store.get().blocks?.data) actions.loadBlocks();
      }
      store.set((s) => ({ sources: { ...s.sources, data: withSource(s.sources.data, source) } }));
      refreshCoverage();
      notify("idle", "Quelle hinzugefügt – sie wird beim nächsten Lauf abgerufen.");
      return null;
    } catch (error) {
      return error.message;
    }
  },

  loadCoverage: () => loadInto(store, "coverage", () => bridge.request("sources.coverage")),
  fetchSources: async () => (await bridge.request("sources.list")).items ?? [],
  fetchChannelNames: async () => (await bridge.request("channels.list")).items ?? [],

  /** Ordnet eine Quelle genau diesen Kanälen zu (leer = alle); gibt bei Ablehnung die Meldung für den Dialog zurück, sonst null. */
  async setSourceChannels(id, channelIds) {
    try {
      const source = await bridge.request("sources.setChannels", { id, channelIds });
      store.set((s) => ({ sources: { ...s.sources, data: withSource(s.sources.data, source) } }));
      actions.loadCoverage();
      return null;
    } catch (error) {
      return error.message;
    }
  },

  /** Ordnet einem Kanal genau diese Quellen zu; Meldung bei Ablehnung, sonst null. */
  async setChannelSources(channel, sourceIds) {
    try {
      const { item } = await bridge.request("channels.setSources", { id: channel.id, sourceIds });
      if (store.get().interests?.data) replaceChannel(item);
      if (store.get().route?.tab === "sources") {
        actions.loadSources();
        actions.loadCoverage();
      }
      notify("idle", `Quellen für „${channel.name}“ zugeordnet.`);
      return null;
    } catch (error) {
      return error.message;
    }
  },

  loadBlocks: () => loadInto(store, "blocks", () => bridge.request("blocks.list")),

  /** Sperrt eine Domain oder ein Konto; gibt bei Ablehnung die Meldung für das Formular zurück, sonst null. */
  async addBlock(input) {
    try {
      const block = await bridge.request("blocks.add", input);
      afterBlock(block);
      return null;
    } catch (error) {
      return error.message;
    }
  },

  /** „Quelle sperren“ an einer Quelle: sperrt ihr Konto bzw. ihre Domain. */
  async blockSource(id, name) {
    if (!(await confirmDialog({
      title: "Quelle sperren", message: `„${name}“ sperren? Läufe überspringen sie und alles, was auf sie verweist.`,
      confirmLabel: "Sperren", confirmIcon: "block", danger: true,
    }))) return;
    try {
      afterBlock(await bridge.request("blocks.addForSource", { id }));
    } catch (error) {
      notify("error", `Sperren fehlgeschlagen: ${error.message}`);
    }
  },

  async removeBlock(id, label) {
    try {
      await bridge.request("blocks.remove", { id });
      store.set((s) => ({ blocks: { ...s.blocks, data: withoutBlock(s.blocks.data, id) } }));
      notify("idle", `Sperre für ${label} aufgehoben.`);
      refreshCoverage();
      if (store.get().sources?.data) actions.loadSources();
      if (store.get().sourceSuggestions?.data) actions.loadSuggestions();
    } catch (error) {
      notify("error", `Aufheben fehlgeschlagen: ${error.message}`);
    }
  },

  /** Legt einen privaten Feed an; die Adresse geht nur zum Host. Gibt bei Ablehnung die Meldung zurück, sonst null. */
  async addPrivateFeed({ url, label }) {
    try {
      const source = await bridge.request("sources.addPrivateFeed", { url, label }, { timeoutMs: 60000 });
      store.set((s) => ({ sources: { ...s.sources, data: withSource(s.sources.data, source) } }));
      refreshCoverage();
      notify("idle", `Privater Feed „${source.label}“ hinzugefügt – die Adresse liegt verschlüsselt und wird nicht mehr angezeigt.`);
      return null;
    } catch (error) {
      return error.message;
    }
  },

  /** Ersetzt die Adresse eines privaten Feeds; Meldung bei Ablehnung, sonst null. */
  async replacePrivateFeed(id, url) {
    try {
      const source = await bridge.request("sources.replacePrivateFeed", { id, url }, { timeoutMs: 60000 });
      store.set((s) => ({ sources: { ...s.sources, data: withSource(s.sources.data, source) } }));
      refreshCoverage();
      notify("idle", `Adresse von „${source.label}“ ersetzt.`);
      return null;
    } catch (error) {
      return error.message;
    }
  },

  /**
   * Lässt Claude Quellen zu { topic }, { interestId } oder { channelId } vorschlagen; die App prüft sie, legt aber nichts an. Gibt die
   * Vorschläge zurück und wirft bei Ablehnung. Der Aufruf kann Minuten dauern.
   */
  suggestWithClaude: async (input) => (await bridge.request("sources.suggestWithClaude", input, { timeoutMs: 6 * 60 * 1000 })).items ?? [],

  /** Quellenvorschläge aus dem Themenkatalog für die gewählten Themen. */
  loadSuggestions: () => loadInto(store, "sourceSuggestions", () => bridge.request("sources.suggestions")),

  /** Holt die Vorschläge direkt (für den Dialog); wirft bei Fehler. */
  fetchSuggestions: async (channelId) => (await bridge.request("sources.suggestions", channelId ? { channelId } : undefined)).items ?? [],

  /**
   * Legt die angehakten Vorschläge an (Nutzdaten wie sources.addMany). Gibt bei Ablehnung die Meldung zurück, sonst null;
   * danach werden Themen (Stand je Kanal), Quellen und Vorschläge neu geladen.
   */
  async adoptSources(payload) {
    if (!payload?.items?.length) return null;
    try {
      const result = await bridge.request("sources.addMany", payload);
      notify("idle", `${addedMessage(result)} Zu sehen unter Quellen.`);
      if (store.get().interests?.data) actions.loadInterests();
      if (store.get().sources?.data) actions.loadSources();
      refreshCoverage();
      if (store.get().sourceSuggestions?.data) actions.loadSuggestions();
      return null;
    } catch (error) {
      return error.message;
    }
  },

  /** „Alle Vorschläge für meine Themen übernehmen“ eines Kanals; die Quellen sind ihm danach zugeordnet. */
  async adoptChannelSuggestions(channel) {
    try {
      const items = await actions.fetchSuggestions(channel.id);
      const payload = addAllPayload(items);
      if (payload.items.length === 0) {
        notify("idle", `Die Vorschläge für ${channel.name} sind schon alle eingetragen.`);
        return;
      }
      const message = await actions.adoptSources(payload);
      if (message) notify("error", `Vorschläge nicht übernommen: ${message}`);
    } catch (error) {
      notify("error", `Vorschläge nicht geladen: ${error.message}`);
    }
  },

  /** Lädt die Stimmen aus dem ElevenLabs-Konto für die Auswahl der Sprecher. */
  loadElevenVoices: () => loadInto(store, "elevenVoices", () => bridge.request("speech.elevenVoices")),

  async toggleSource(id, enabled) {
    try {
      const source = await bridge.request("sources.toggle", { id, enabled });
      store.set((s) => ({ sources: { ...s.sources, data: withSource(s.sources.data, source) } }));
      refreshCoverage();
    } catch (error) {
      notify("error", `Umschalten fehlgeschlagen: ${error.message}`);
    }
  },

  async deleteSource(id, name) {
    if (!(await confirmDialog({
      title: "Quelle löschen", message: `„${name}“ löschen? Bisherige Fundstücke bleiben erhalten.`,
      confirmLabel: "Löschen", confirmIcon: "delete", danger: true,
    }))) return;
    try {
      await bridge.request("sources.delete", { id });
      store.set((s) => ({ sources: { ...s.sources, data: withoutSource(s.sources.data, id) } }));
      refreshCoverage();
      notify("idle", `Quelle „${name}“ gelöscht.`);
    } catch (error) {
      notify("error", `Löschen fehlgeschlagen: ${error.message}`);
    }
  },

  loadProjects: () => loadInto(store, "projects", () => bridge.request("projects.list")),

  /** Nativer Ordnerdialog für den Dialog „Projekt hinzufügen“; gibt den Pfad zurück oder null bei Abbruch. */
  async pickProjectFolder() {
    try {
      const picked = await bridge.request("projects.pickFolder");
      return picked?.path ?? null;
    } catch (error) {
      notify("error", `Ordnerdialog nicht geöffnet: ${error.message}`);
      return null;
    }
  },

  /** Trägt ein Projekt ein, optional mit Notizen; gibt bei Ablehnung die Meldung für den Dialog zurück, sonst null. */
  async addProject({ path, notes }) {
    let project;
    try {
      project = await bridge.request("projects.add", { path: String(path ?? "").trim() });
    } catch (error) {
      return error.message;
    }
    const text = String(notes ?? "").trim();
    if (text !== "") {
      try {
        project = await bridge.request("projects.saveNotes", { id: project.id, notes: text });
      } catch (error) {
        notify("error", `Projekt eingetragen, Notizen nicht gespeichert: ${error.message}`);
      }
    }
    store.set((s) => ({ projects: { ...s.projects, data: withProject(s.projects.data, project) } }));
    notify("idle", `Projekt „${project.name}“ eingetragen – der Steckbrief entsteht im Hintergrund.`);
    return null;
  },

  /** Speichert die Notizen; gibt bei Ablehnung die Meldung für den Dialog zurück, sonst null. */
  async saveProjectNotes(id, notes) {
    try {
      const project = await bridge.request("projects.saveNotes", { id, notes });
      store.set((s) => ({ projects: { ...s.projects, data: withProject(s.projects.data, project) } }));
      notify("idle", "Notizen gespeichert.");
      return null;
    } catch (error) {
      return error.message;
    }
  },

  async refreshBrief(id) {
    try {
      await bridge.request("projects.refreshBrief", { id });
      notify("running", "Steckbrief wird aktualisiert.");
    } catch (error) {
      notify("error", `Aktualisierung nicht gestartet: ${error.message}`);
    }
  },

  async removeProject(id, name) {
    if (!(await confirmDialog({
      title: "Projekt entfernen", message: `„${name}“ entfernen? Steckbrief und Notizen werden gelöscht, bestehende Folgen bleiben.`,
      confirmLabel: "Entfernen", confirmIcon: "delete", danger: true,
    }))) return;
    try {
      await bridge.request("projects.remove", { id });
      store.set((s) => ({ projects: { ...s.projects, data: withoutProject(s.projects.data, id) } }));
      notify("idle", `Projekt „${name}“ entfernt.`);
    } catch (error) {
      notify("error", `Entfernen fehlgeschlagen: ${error.message}`);
    }
  },

  async sendToTelegram(id) {
    try {
      const result = await bridge.request("telegram.sendEpisode", { id }, { timeoutMs: 120000 });
      const parts = [result?.audio ? "Audio" : null, result?.report ? "Bericht" : null].filter(Boolean);
      const notes = Array.isArray(result?.notes) && result.notes.length > 0 ? ` ${result.notes.join(" ")}` : "";
      notify("idle", `An Telegram gesendet: ${parts.join(" und ") || "nichts"}.${notes}`);
    } catch (error) {
      notify("error", `Nicht an Telegram gesendet: ${error.message}`);
    }
  },

  async openFolder(id) {
    try {
      await bridge.request("episodes.openFolder", { id });
    } catch (error) {
      notify("error", `Ordner nicht geöffnet: ${error.message}`);
    }
  },

  loadUpdate: () => loadInto(store, "update", () => bridge.request("update.get")),

  async checkUpdate() {
    try {
      replaceUpdate(await bridge.request("update.check"));
    } catch (error) {
      notify("error", `Suche nach Updates fehlgeschlagen: ${error.message}`);
    }
  },

  async installUpdate() {
    try {
      // Bei Erfolg beendet sich die App für die Installation; eine Antwort kommt dann nicht mehr.
      replaceUpdate(await bridge.request("update.install"));
    } catch (error) {
      notify("error", `Update nicht installiert: ${error.message}`);
      actions.loadUpdate();
    }
  },

  async toggleInterest(item, selected) {
    try {
      const { item: updated } = await bridge.request("interests.toggle", { id: item.id, selected });
      replaceInterest(updated);
      actions.loadInterests(); // Stand der Quellenvorschläge je Kanal hängt an der Auswahl
    } catch (error) {
      notify("error", `Thema nicht geändert: ${error.message}`);
      if (error.code === "NOT_FOUND") actions.loadInterests();
    }
  },

  fetchChannelTemplates: async () => (await bridge.request("channels.list")).templates ?? [],

  /** Legt einen Kanal an; gibt bei Ablehnung die Meldung für den Dialog zurück, sonst null. */
  async addChannel(input) {
    try {
      const { item } = await bridge.request("channels.add", input);
      notify("idle", `Kanal „${item.name}“ angelegt.`);
      actions.loadInterests();
      return null;
    } catch (error) {
      return error.message;
    }
  },

  /** Speichert Name, Blickwinkel, Schwellen und Suchauftrag eines Kanals; Meldung bei Ablehnung, sonst null. */
  async saveChannel(input) {
    try {
      const { item } = await bridge.request("channels.update", input);
      replaceChannel(item);
      notify("idle", `Kanal „${item.name}“ gespeichert.`);
      return null;
    } catch (error) {
      if (error.code === "NOT_FOUND") actions.loadInterests();
      return error.message;
    }
  },

  /** Setzt die Wichtigkeit eines Kanals (LOW, NORMAL, HIGH). */
  setChannelPriority: (channel, priority) => changeChannel("channels.setPriority", { id: channel.id, priority }, "Wichtigkeit nicht gespeichert"),

  /** Pausiert einen Kanal oder setzt ihn fort. */
  setChannelActive: (channel, active) => changeChannel("channels.setActive", { id: channel.id, active }, active ? "Kanal nicht fortgesetzt" : "Kanal nicht pausiert"),

  async deleteChannel(channel) {
    if (!(await confirmDialog({
      title: "Kanal löschen", message: deleteChannelMessage(channel), confirmLabel: "Löschen", confirmIcon: "delete", danger: true,
    }))) return;
    try {
      await bridge.request("channels.delete", { id: channel.id });
      notify("idle", `Kanal „${channel.name}“ gelöscht.`);
    } catch (error) {
      notify("error", `Löschen fehlgeschlagen: ${error.message}`);
    }
    actions.loadInterests();
    if (store.get().sources?.data) actions.loadSources();
  },

  /** Legt ein eigenes Thema an (id null) oder ändert es; gibt bei Ablehnung die Meldung für den Dialog zurück, sonst null. */
  async saveInterest({ id, channelId, name, description }) {
    try {
      const fields = { channelId, name, description };
      const { item } = await bridge.request(id === null ? "interests.add" : "interests.update", id === null ? fields : { id, ...fields });
      replaceInterest(item);
      notify("idle", id === null ? `Thema „${item.name}“ angelegt.` : `Thema „${item.name}“ gespeichert.`);
      return null;
    } catch (error) {
      if (error.code === "NOT_FOUND") actions.loadInterests();
      return error.message;
    }
  },

  async loadOnboarding() {
    actions.loadInterests();
    loadInto(store, "claudeProfiles", () => bridge.request("claude.profiles"));
    loadInto(store, "voices", () => bridge.request("speech.voices"));
    const data = await loadInto(store, "onboardingState", () => bridge.request("onboarding.state"));
    if (data && !store.get().onboarding) store.set({ onboarding: initialWizard(data) });
  },

  setWizard: (patch) => store.get().onboarding && store.set((s) => ({ onboarding: { ...s.onboarding, ...patch } })),

  /** Wechselt den Schritt des Assistenten; der Schritt „Quellen“ lädt die Vorschläge zu den gewählten Themen neu. */
  goToStep(index) {
    const entering = ONBOARDING_STEPS[index]?.id === "sources";
    actions.setWizard({ step: index, error: null, ...(entering ? { picks: null } : {}) });
    if (entering) {
      store.set({ sourceSuggestions: idle() });
      actions.loadSuggestions();
    }
  },

  /** „Weiter“ im Schritt „Quellen“: legt die angehakten Vorschläge an, dann geht es zum nächsten Schritt. */
  async adoptOnboardingSources(index) {
    const wizard = store.get().onboarding;
    if (!wizard || wizard.busy) return;
    const items = store.get().sourceSuggestions?.data?.items ?? [];
    const payload = addManyPayload(items, wizard.picks ?? initialPicks(items));
    if (payload.items.length > 0) {
      actions.setWizard({ busy: true, error: null });
      const message = await actions.adoptSources(payload);
      actions.setWizard({ busy: false });
      if (message) {
        actions.setWizard({ error: `Quellen nicht übernommen: ${message}` });
        return;
      }
    }
    actions.goToStep(index + 1);
  },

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

  /** Reicht einen Tipp ein; gibt bei Ablehnung die Meldung für den Dialog zurück, sonst null. */
  async addTip({ url, note }) {
    const invalid = tipUrlError(url);
    if (invalid) return invalid;
    try {
      const { item } = await bridge.request("tips.add", { url: url.trim(), note: note?.trim() || null });
      store.set((s) => ({ tips: { ...s.tips, data: withTip(s.tips.data, item) } }));
      notify("idle", "Tipp eingereicht – er kommt in den nächsten Lauf.");
      return null;
    } catch (error) {
      return error.message;
    }
  },

  async deleteTip(item) {
    if (!(await confirmDialog({ title: "Tipp löschen", message: `„${item.url}“ löschen?`, confirmLabel: "Löschen", confirmIcon: "delete", danger: true }))) return;
    try {
      await bridge.request("tips.delete", { id: item.id });
      store.set((s) => ({ tips: { ...s.tips, data: withoutTip(s.tips.data, item.id) } }));
      notify("idle", "Tipp gelöscht.");
    } catch (error) {
      notify("error", `Löschen fehlgeschlagen: ${error.message}`);
      actions.loadTips();
    }
  },

  async deleteInterest(item) {
    if (!(await confirmDialog({ title: "Thema löschen", message: `„${item.name}“ löschen?`, confirmLabel: "Löschen", confirmIcon: "delete", danger: true }))) return;
    try {
      await bridge.request("interests.delete", { id: item.id });
      store.set((s) => ({ interests: { ...s.interests, data: withoutInterest(s.interests.data, item.id) } }));
      notify("idle", `Thema „${item.name}“ gelöscht.`);
    } catch (error) {
      notify("error", `Löschen fehlgeschlagen: ${error.message}`);
      if (error.code === "NOT_FOUND") actions.loadInterests();
    }
  },
};

const replaceUpdate = (data) => store.set({ update: { status: "ready", data, error: null } });
const replaceChannel = (item) => store.set((s) => ({ interests: { ...s.interests, data: withChannel(s.interests.data, item) } }));
const replaceInterest = (item) => store.set((s) => ({ interests: { ...s.interests, data: withInterest(s.interests.data, item) } }));

const players = createPlayerCache();
// Eingaben, die beim Tippen nicht neu zeichnen sollen (Schlüssel der Ersteinrichtung); er geht nur Richtung Host.
const drafts = { elevenLabsKey: "" };
const ctx = { bridge, store, actions, players, drafts };

for (const tab of TABS) {
  tabsNav.append(el("a", { class: "tab", href: buildRoute(tab.id), "data-tab": tab.id }, el("i"), tab.label));
}

const router = createRouter(window, (route) => {
  dismissDialog(); // ein offener Dialog gehört zum verlassenen Bereich
  closeLightbox(true);
  store.set({ route });
  VIEWS[route.tab]?.enter(ctx, route);
});

bridge.on("navigate", (payload) => payload?.route && router.navigate(payload.route));
// Hauptschalter im Tray umgeschaltet.
bridge.on("status.changed", () => actions.loadStatus());
// Tray „Letzte Folge abspielen“: Die Folge kommt im Archiv ins Deck und spielt; das Deck dort nimmt denselben Player.
bridge.on("player.play", (payload) => {
  if (!payload?.episode) return;
  router.navigate(buildRoute("episodes", payload.episode.id));
  players.play(payload.episode);
});
// Fortschritt und Ergebnis der Update-Suche (auch vom Tray ausgelöst).
bridge.on("update.changed", (payload) => payload && replaceUpdate(payload));
bridge.on("brief.updated", () => {
  if (store.get().route?.tab === "projects") actions.loadProjects();
});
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
  if (state.route?.tab === "episodes" && payload?.kind !== "OVERVIEW") actions.loadEpisodes();
  if (state.route?.tab === "digest") actions.loadDigest();
  if (state.route?.tab === "sources") {
    actions.loadSources();
    actions.loadCoverage();
  }
  if (state.route?.tab === "overview" && state.run.data?.id === payload?.runId) actions.loadRun(payload.runId);
});

bridge.on("usage.warning", (payload) => {
  const state = store.get();
  notify("paused", warningText(payload));
  // Ist der aktuelle Monat gerade sichtbar, zeigt die Ansicht den neuen Stand.
  if (state.route?.tab === "usage" && warningAffects(state.usage.data, payload)) actions.loadUsage(state.route.params[0]);
});

let rendered = { key: null, deps: [] };
let onboarding = false;
let shownView = null;

/** Meldet der bisherigen Ansicht, dass sie den Platz räumt (z. B. liegt dann keine Folge mehr im Deck). */
function show(view) {
  if (shownView !== view) shownView?.leave?.(ctx);
  shownView = view;
}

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
    show(onboardingView);
    main.classList.remove("view--bare", "view--flush");
    main.replaceChildren(el("h1", { class: "view__title" }, "Ersteinrichtung"), onboardingView.render(state, ctx));
    enhance(main);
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

  show(view ?? null);
  main.classList.toggle("view--bare", view?.bare === true);
  // Ansichten mit eigenem Titel und eigener Aufteilung (Einstellungen) füllen die Fläche bis an die Ränder.
  main.classList.toggle("view--flush", view?.flush === true);
  const tab = TABS.find((t) => t.id === route.tab);
  const content = view ? view.render(state, ctx) : placeholder(version);
  if (view?.bare) {
    // Ansichten, die ihre Knoten behalten (Folgen-Archiv), werden nicht neu eingehängt: Bewegung und Scrollstand bleiben.
    if (main.firstChild !== content || main.childNodes.length !== 1) main.replaceChildren(content);
  } else if (view?.flush) {
    main.replaceChildren(content);
  } else {
    main.replaceChildren(el("h1", { class: "view__title" }, tab.label), content);
  }
  enhance(main);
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

// Der Überblick zeichnet nur neu, wenn ein Lauf beginnt oder endet, nicht bei jedem Schritt; Eingaben bleiben so stehen.
store.subscribe((state) => {
  const activity = digestActivity(state.status?.data, state.digestStarting);
  if (activity !== state.digestActivity) store.set({ digestActivity: activity });
});
store.subscribe(render);
// Kassettenansicht (3D oder 2D) und Material-Ansicht: beim Start aus den Einstellungen, danach mit jedem gespeicherten Stand.
// Ohne Antwort der App gilt der Standard 3D.
const applyTapeView = (saved) => {
  setMaterialMode(saved?.materialMode === true);
  setTape3dMode(saved?.cassette3d !== false);
};
let savedSettings = null;
store.subscribe((state) => {
  const saved = state.settings?.data ?? null;
  if (!saved || saved === savedSettings) return;
  savedSettings = saved;
  applyTapeView(saved);
});
bridge.request("settings.get").catch(() => null).then((saved) => { if (!savedSettings) applyTapeView(saved); });
router.start();
loadVersion();
if (store.get().status.status === "idle") actions.loadStatus();
