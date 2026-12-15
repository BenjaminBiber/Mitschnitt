// Einstellungen (contracts/ui-contract.md): links die Bereiche mit Kurzfassung und Markierung für Ungespeichertes, in der
// Mitte die Einstellungen als Zeilen (Beschriftung links, Bedienelement rechts), rechts eine Spalte mit dem, was daraus
// folgt (nächste Läufe, Länge der Folge, Prüfung, Hörprobe, Verbrauch). Bereiche: Allgemein · Zeitplan · Überblick · Folge · Claude ·
// Stimmen · Zugänge · Telegram · Limits · Über & Updates.
// Der Entwurf liegt in state.settingsDraft und zeichnet die Ansicht beim Tippen nicht neu; Markierungen, Kurzfassungen,
// Seitenspalte und Speichern-Leiste folgen ihm direkt im DOM (refreshLive). Erst Speichern prüft und schreibt.
// Schlüssel gehen nur Richtung App; zurück kommt je Dienst nur „hinterlegt ja/nein“.
import { el, icon, badge, sprite, svg, cssVars, emptyState, loadingState, errorState } from "../ui.js";
import { buildRoute } from "../router.js";
import { safeMediaUrl } from "../episode-format.js";
import { renderAbout } from "./about.js";
import { platformOf, systemTexts } from "../platform.js";
import { switchControl, checkBox, chips, framed, stepper, segment, slider, disclosure } from "../controls.js";
import { replay, reducedMotion } from "../motion.js";
import { formatAmount, meterWidth, percentText, serviceLabel, monthLabel } from "../usage-format.js";
import { openTelegramGuide, guideStart, describeProfile } from "../telegram-guide.js";
import {
  SETTINGS_TABS, DAYS, MODEL_STEPS, MODEL_SUGGESTIONS, CASSETTE_VIEWS, cassetteViewText, SPEECH_STYLES, SPEECH_PROVIDERS, NUMBER_FIELDS,
  settingsTab, getPath, setPath, parseNumber, toggleDay, validateSettings, tabOfPath, serverErrors, isDirty,
  secretStatusLabel, claudeCheckText, voiceOptions, changedPaths, minutesText, startTime, nextRuns, tabSummary, telegramPlan,
} from "../settings-form.js";

const FORM_TABS = new Set(["general", "schedule", "overview", "episode", "claude", "speech", "telegram", "limits"]);
const DEFAULT_PREVIEW_TEXT = "Hallo, das ist eine Hörprobe für Mitschnitt. Klingt das gut?";
// Anfragen der Ersteinrichtung; antwortet die App darauf nicht, soll die Ansicht nicht lange warten.
const QUICK_TIMEOUT_MS = 5000;
const CLAUDE_CHECK_TIMEOUT_MS = 180000;
const FOLDER_PICK_TIMEOUT_MS = 600000;
const TELEGRAM_TIMEOUT_MS = 60000;
const SAVED_SHOWN_MS = 1600;

const TAB_KEYS = {
  general: ["folderPick"],
  schedule: [],
  overview: [],
  episode: [],
  claude: ["claudeCheck", "claudeProfiles"],
  speech: ["preview", "pronunciations", "elevenVoices"],
  access: ["secrets"],
  telegram: ["secrets", "telegram"],
  limits: ["usage"],
  about: ["update"],
};

const LEADS = {
  general: "Was Mitschnitt im Hintergrund tut und wohin fertige Folgen zusätzlich kopiert werden.",
  schedule: "An welchen Tagen eine Folge entsteht und wann sie fertig sein soll.",
  overview: "Wann Mitschnitt die Quellen zwischendurch abruft, damit der Überblick aktuell bleibt. Dabei entsteht keine Folge.",
  episode: "Wie viele Themen eine Folge aufnimmt und wie lang sie höchstens wird.",
  claude: "Mitschnitt ruft ausschließlich den lokalen claude-Prozess mit dem gewählten Konto auf – kein API-Schlüssel.",
  speech: "Wer die Folge spricht und wie. Die Hörprobe rechts nutzt die Auswahl sofort, auch ungespeichert.",
  access: "Schlüssel werden verschlüsselt gespeichert und nie wieder angezeigt – hier steht nur, ob einer hinterlegt ist. Änderungen gelten sofort.",
  limits: "Grenzen je Kalendermonat. Ab der Warnschwelle meldet sich Mitschnitt, am Limit wird nichts mehr verbraucht.",
};

const ready = (data) => ({ status: "ready", data, error: null });
const loading = (previous) => ({ status: "loading", data: previous?.data ?? null, error: null });
const failed = (previous, error) => ({ status: "error", data: previous?.data ?? null, error });

export const settingsView = {
  /** Die Ansicht trägt ihren Titel selbst (in der Spalte links) und füllt die Fläche bis an die Ränder. */
  flush: true,

  keys(route) {
    const tab = settingsTab(route.params);
    const form = FORM_TABS.has(tab) ? ["settings", "settingsSave"] : [];
    return [...form, ...TAB_KEYS[tab], "settingsMessage"];
  },

  enter(ctx, route) {
    const state = ctx.store.get();
    const tab = settingsTab(route.params);
    if (state.settingsMessage) ctx.store.set({ settingsMessage: null });
    // Ein ungespeicherter Entwurf bleibt beim Wechsel der Bereiche erhalten.
    if (!state.settings?.data || !isDirty(state.settings.data, state.settingsDraft)) loadSettings(ctx);
    if (tab === "access" || tab === "telegram" || !state.secrets?.data) loadSecrets(ctx);
    if (tab === "speech") {
      loadPronunciations(ctx);
      if (!state.elevenVoices?.data && state.elevenVoices?.status !== "loading") ctx.actions.loadElevenVoices?.();
    }
    if (tab === "claude" && !state.claudeProfiles) loadClaudeProfiles(ctx);
    if (tab === "limits" && state.usage?.status !== "loading" && !currentUsage(state.usage?.data)) ctx.actions.loadUsage?.();
    if (tab === "about") ctx.actions.loadUpdate();
  },

  /** Beim Verlassen vergisst die Ansicht den letzten Bereich: der nächste Besuch beginnt ohne Bewegung. */
  leave() {
    lastTab = null;
    motion = null;
    mounted = null;
  },

  render(state, ctx) {
    const tab = settingsTab(state.route.params);
    if (lastTab !== null && lastTab !== tab) motion = { from: lastTab, to: tab, start: now() };
    lastTab = tab;
    const changed = changedPaths(state.settings?.data, draftOf(state));
    const nav = sideNav(tab, state, changed);
    const panel = el("section", { class: "set__panel", "aria-labelledby": `set-tab-${tab}` }, panelContent(tab, state, ctx, changed));
    const aside = el("aside", { class: "set__aside", "aria-label": "Auswirkungen" }, asideCards(tab, state, ctx));
    const bar = FORM_TABS.has(tab) ? saveBar(state, ctx, changed) : null;
    const root = el("div", { class: "set" },
      el("div", { class: "set__side" }, el("h1", { class: "set__title" }, "Einstellungen"), nav, stateLine(changed)),
      el("div", { class: `set__main${tab === "about" ? " set__main--single" : ""}` }, panel, aside),
      bar);
    // Nach dem Einhängen, vor dem nächsten Bild: Marke setzen und einen laufenden Bereichswechsel fortsetzen.
    queueMicrotask(() => mount({ root, nav, panel, bar, tab, ctx, saved: state.settingsSave?.status === "saved" }));
    return root;
  },
};

// ---------- Navigation: gleitende Tintenmarke ----------
// Beim Wechsel zeichnet die Ansicht mehrfach neu (Einstellungen laden nach). Die Bewegung hängt deshalb nicht an einem
// Knoten: Sie merkt sich Start und Zeitpunkt des Wechsels und setzt auf jeder neuen Navigation an der Stelle fort, an
// der die alte aufgehört hat (Web Animations mit vorgestellter Zeit). Die Marke holt aus, bevor sie gleitet.

const INK_MS = 520;
const PANEL_MS = 420;
const INK_EASE = "cubic-bezier(.5,-.45,.3,1)";
let lastTab = null;
let motion = null; // { from, to, start } des laufenden Wechsels
let mounted = null; // { root, nav, panel, bar, tab, ctx } der gezeigten Ansicht, für refreshLive und die Fensterbreite

const now = () => globalThis.performance?.now?.() ?? Date.now();

/** Lage eines Eintrags der Navigation als Stil der Marke; null, wenn es ihn nicht gibt. */
function inkFrame(nav, tab) {
  const link = [...nav.querySelectorAll(".snav__item")].find((a) => a.dataset.tab === tab);
  return link ? { transform: `translate(${link.offsetLeft}px,${link.offsetTop}px)`, width: `${link.offsetWidth}px`, height: `${link.offsetHeight}px` } : null;
}

/**
 * Setzt die Marke auf den aktiven Bereich. Läuft gerade ein Wechsel, gleitet sie vom alten herüber und der Inhalt
 * fährt aus derselben Richtung ein – auch wenn die Navigation inzwischen neu gezeichnet wurde. Ohne Layout (Tests, nicht
 * eingehängt) bleibt der aktive Eintrag schlicht gefüllt.
 */
function mount(view) {
  const { root, nav, panel, bar, tab } = view;
  if (!root.isConnected) return;
  mounted = view;
  if (view.saved && bar) {
    // „Gespeichert“ steht kurz da, dann fährt die Leiste weg.
    setTimeout(() => { if (mounted === view && !bar.classList.contains("is-dirty")) bar.classList.remove("is-open"); }, SAVED_SHOWN_MS);
  }
  const ink = nav.querySelector(".snav__ink");
  const target = inkFrame(nav, tab);
  if (!ink || !target) return;
  Object.assign(ink.style, target);
  nav.classList.add("has-ink");

  const elapsed = motion && motion.to === tab ? now() - motion.start : Infinity;
  if (elapsed >= INK_MS || reducedMotion() || typeof ink.animate !== "function") {
    motion = null;
    return;
  }
  const origin = inkFrame(nav, motion.from);
  if (!origin) return;
  ink.animate([origin, target], { duration: INK_MS, easing: INK_EASE }).currentTime = elapsed;
  if (elapsed < PANEL_MS) {
    const order = SETTINGS_TABS.map((t) => t.id);
    const shift = order.indexOf(tab) > order.indexOf(motion.from) ? 24 : -24;
    for (const part of [panel, root.querySelector(".set__aside")]) {
      if (!part) continue;
      part.animate([{ opacity: 0, transform: `translateY(${shift}px)` }, { opacity: 1, transform: "none" }],
        { duration: PANEL_MS, easing: "cubic-bezier(.2,.7,.2,1)" }).currentTime = elapsed;
    }
  }
}

globalThis.window?.addEventListener?.("resize", () => {
  if (!mounted?.root.isConnected) return;
  const frame = inkFrame(mounted.nav, mounted.tab);
  if (frame) Object.assign(mounted.nav.querySelector(".snav__ink").style, frame);
});

// ---------- Aktionen ----------

async function loadSettings(ctx) {
  const { store, bridge } = ctx;
  store.set((s) => ({ settings: loading(s.settings) }));
  try {
    const data = await bridge.request("settings.get");
    store.set({ settings: ready(data), settingsDraft: data, settingsSave: null });
  } catch (error) {
    store.set((s) => ({ settings: failed(s.settings, error) }));
  }
}

const draftOf = (state) => state.settingsDraft ?? state.settings?.data ?? null;

/** Ändert den Entwurf ohne Neuzeichnen (settingsDraft gehört zu keinem Schlüssel) und zieht die Anzeige nach. */
function edit(ctx, path, value) {
  ctx.store.set((s) => ({ settingsDraft: setPath(draftOf(s), path, value) }));
  refreshLive(ctx);
}

const editNumber = (ctx, spec) => (raw) => edit(ctx, spec.path, parseNumber(raw, { integer: spec.integer !== false }));

async function saveSettings(ctx) {
  const { store, bridge } = ctx;
  const draft = draftOf(store.get());
  if (!draft || store.get().settingsSave?.status === "saving") return;
  const local = validateSettings(draft);
  if (local.length > 0) {
    store.set({ settingsSave: { status: "error", errors: local } });
    return;
  }
  store.set({ settingsSave: { status: "saving", errors: [] } });
  try {
    const saved = await bridge.request("settings.save", draft);
    store.set({ settings: ready(saved), settingsDraft: saved, settingsSave: { status: "saved", errors: [] } });
  } catch (error) {
    const errors = error.code === "VALIDATION" ? serverErrors(error.message).map((text) => ({ message: text })) : [{ message: `Nicht gespeichert: ${error.message}` }];
    store.set({ settingsSave: { status: "error", errors } });
  }
}

function discardDraft(ctx) {
  const saved = ctx.store.get().settings?.data ?? null;
  // Ein neuer Wert für settingsSave zeichnet neu, auch wenn vorher nichts gemeldet war.
  ctx.store.set({ settingsDraft: saved, settingsSave: { status: "discarded", errors: [] } });
}

function say(ctx, kind, text) {
  ctx.store.set({ settingsMessage: text ? { kind, text } : null });
}

async function loadSecrets(ctx) {
  const { store, bridge } = ctx;
  store.set((s) => ({ secrets: loading(s.secrets) }));
  try {
    store.set({ secrets: ready(await bridge.request("secrets.status")) });
    refreshLive(ctx); // Kurzfassung „n von m hinterlegt“ auch in den anderen Bereichen
  } catch (error) {
    store.set((s) => ({ secrets: failed(s.secrets, error) }));
  }
}

function replaceSecret(ctx, entry) {
  ctx.store.set((s) => {
    const items = (s.secrets?.data?.items ?? []).map((item) => (item.service === entry.service ? entry : item));
    return { secrets: ready({ items }) };
  });
}

async function setSecret(ctx, service, label, input) {
  const value = String(input.value ?? "").trim();
  if (!value) {
    say(ctx, "error", `Bitte zuerst den Wert für ${label} eingeben.`);
    return;
  }
  try {
    const entry = await ctx.bridge.request("secrets.set", { service, value });
    input.value = "";
    changedSecret = service;
    replaceSecret(ctx, entry);
    say(ctx, "ok", `${label} ist hinterlegt.`);
  } catch (error) {
    say(ctx, "error", `${label} nicht hinterlegt: ${error.message}`);
  }
}

async function clearSecret(ctx, service, label) {
  if (!globalThis.confirm?.(`${label} wirklich entfernen?`)) return;
  try {
    const entry = await ctx.bridge.request("secrets.clear", { service });
    changedSecret = service;
    replaceSecret(ctx, entry);
    say(ctx, "ok", `${label} entfernt.`);
  } catch (error) {
    say(ctx, "error", `${label} nicht entfernt: ${error.message}`);
  }
}

let changedSecret = null; // Dienst, dessen Kennzeichen beim nächsten Zeichnen einmal aufspringt

async function loadPronunciations(ctx) {
  const { store, bridge } = ctx;
  store.set((s) => ({ pronunciations: loading(s.pronunciations) }));
  try {
    store.set({ pronunciations: ready(await bridge.request("pronunciations.list")) });
  } catch (error) {
    store.set((s) => ({ pronunciations: failed(s.pronunciations, error) }));
  }
}

async function changePronunciation(ctx, type, payload, done) {
  try {
    await ctx.bridge.request(type, payload);
    say(ctx, "ok", done);
  } catch (error) {
    say(ctx, "error", `Aussprache: ${error.message}`);
  }
  await loadPronunciations(ctx);
}

async function previewSpeech(ctx) {
  const { store, bridge } = ctx;
  const state = store.get();
  if (state.preview?.status === "loading") return;
  const text = String(state.previewText ?? DEFAULT_PREVIEW_TEXT).trim();
  const speech = draftOf(state)?.speech;
  store.set((s) => ({ preview: loading(s.preview) }));
  try {
    store.set({ preview: ready(await bridge.request("speech.preview", speech ? { text, speech } : { text })) });
  } catch (error) {
    store.set((s) => ({ preview: failed(s.preview, error) }));
  }
}

async function loadClaudeProfiles(ctx) {
  ctx.store.set({ claudeProfiles: loading(null) });
  try {
    ctx.store.set({ claudeProfiles: ready(await ctx.bridge.request("claude.profiles", undefined, { timeoutMs: QUICK_TIMEOUT_MS })) });
  } catch (error) {
    ctx.store.set({ claudeProfiles: failed(null, error) });
  }
}

async function checkClaude(ctx) {
  const { store, bridge } = ctx;
  if (store.get().claudeCheck?.status === "loading") return;
  const claude = draftOf(store.get())?.claude ?? {};
  store.set({ claudeCheck: loading(null) });
  try {
    const result = await bridge.request("claude.check", { profile: claude.profile, executablePath: claude.executablePath ?? null },
      { timeoutMs: CLAUDE_CHECK_TIMEOUT_MS });
    store.set({ claudeCheck: ready(result) });
  } catch (error) {
    store.set({ claudeCheck: failed(null, error) });
  }
}

/** Übernimmt den Zustand aus telegram.connect/disconnect in den gespeicherten Stand und den Entwurf. */
function applyTelegram(ctx, status) {
  const patch = (telegram) => ({
    ...(telegram ?? {}),
    enabled: status.enabled,
    chatId: status.connected ? status.chatId ?? null : null,
    chatName: status.connected ? status.chatName ?? null : null,
  });
  ctx.store.set((s) => {
    const draft = draftOf(s);
    return {
      settings: s.settings?.data ? ready({ ...s.settings.data, telegram: patch(s.settings.data.telegram) }) : s.settings,
      settingsDraft: draft ? { ...draft, telegram: patch(draft.telegram) } : s.settingsDraft,
    };
  });
}

async function telegramAction(ctx, action, run) {
  if (ctx.store.get().telegram?.status === "busy") return;
  ctx.store.set({ telegram: { status: "busy", action } });
  try {
    await run();
  } finally {
    ctx.store.set({ telegram: null });
  }
}

const connectTelegram = (ctx) => telegramAction(ctx, "connect", async () => {
  try {
    const status = await ctx.bridge.request("telegram.connect", undefined, { timeoutMs: TELEGRAM_TIMEOUT_MS });
    applyTelegram(ctx, status);
    const done = describeProfile(status.profile);
    say(ctx, "ok", `Verbunden mit ${status.chatName}${status.botName ? ` über @${status.botName}` : ""} – eine Bestätigung ist unterwegs.${done ? ` ${done}` : ""}`);
  } catch (error) {
    say(ctx, "error", `Nicht verbunden: ${error.message}`);
  }
});

const testTelegram = (ctx) => telegramAction(ctx, "test", async () => {
  try {
    await ctx.bridge.request("telegram.test", undefined, { timeoutMs: TELEGRAM_TIMEOUT_MS });
    say(ctx, "ok", "Testnachricht gesendet.");
  } catch (error) {
    say(ctx, "error", `Testnachricht nicht gesendet: ${error.message}`);
  }
});

async function disconnectTelegram(ctx) {
  if (!globalThis.confirm?.("Telegram-Chat trennen? Folgen gehen dann nicht mehr an Telegram; der Bot-Token bleibt hinterlegt.")) return;
  await telegramAction(ctx, "disconnect", async () => {
    try {
      applyTelegram(ctx, await ctx.bridge.request("telegram.disconnect"));
      say(ctx, "ok", "Telegram-Chat getrennt.");
    } catch (error) {
      say(ctx, "error", `Nicht getrennt: ${error.message}`);
    }
  });
}

function telegramGroups(ctx, draft, state, { changed, invalidPaths }) {
  const plan = telegramPlan(draft.telegram);
  const sw = (path, label, fallback) => {
    const value = getPath(draft, path);
    return switchControl({ id: fieldId(path), checked: value === undefined ? fallback : value, label, onChange: (checked) => edit(ctx, path, checked) });
  };
  return [
    group("inbox", "Zustellung", [
      row("telegram.enabled", "Folgen automatisch senden", plan.connected
        ? "Jede fertige Folge geht nach dem Lauf in den verbundenen Chat; bei Flaute ein kurzer Hinweis."
        : "Wirkt, sobald ein Chat verbunden ist.", sw("telegram.enabled", "Folgen automatisch senden", false), { changed }),
      row("telegram.sendAudio", "Audio", "Die MP3 mit Titel und Aufhänger, abspielbar in Telegram (bis 50 MB).",
        sw("telegram.sendAudio", "Audio", true), { changed, invalid: invalidPaths.has("telegram.sendAudio") }),
      row("telegram.sendReport", "Bericht zum Lesen", "Je Thema Zusammenfassung, Einsatzidee, Belege mit Quellen, Hintergrund und Links. Ohne Audio kommt er immer.",
        sw("telegram.sendReport", "Bericht zum Lesen", true), { changed }),
    ]),
  ];
}

async function pickOutputFolder(ctx) {
  const { store, bridge } = ctx;
  store.set({ folderPick: loading(null) });
  try {
    const result = await bridge.request("outputFolder.pick", undefined, { timeoutMs: FOLDER_PICK_TIMEOUT_MS });
    const path = typeof result === "string" ? result : result?.path;
    if (path) store.set((s) => ({ settingsDraft: setPath(draftOf(s), "outputFolder", path) }));
    store.set({ folderPick: ready(result) });
  } catch (error) {
    store.set({ folderPick: failed(null, error) });
  }
}

// ---------- Mitlaufende Anzeige ----------

/** Zahlen, die neben einem Wert stehen und aus dem Entwurf folgen. */
const AFTER = {
  "schedule.leadMinutes": (d) => {
    const start = startTime(d?.schedule);
    return start ? `Start um ${start}` : "";
  },
  maxDialogueSeconds: (d) => minutesText(d?.maxDialogueSeconds),
  maxClosingSeconds: (d) => minutesText(d?.maxClosingSeconds),
};

const summaryInfo = (state) => {
  const provider = draftOf(state)?.speech?.provider;
  const texts = systemTexts(platformOf(state.version));
  return {
    secrets: state.secrets?.data?.items ?? null,
    version: state.version?.data?.version ?? null,
    claudeOk: state.claudeCheck?.status === "ready" ? claudeCheckText(state.claudeCheck.data).ok : null,
    providerLabel: provider === "windows" ? texts.fallbackProvider : SPEECH_PROVIDERS.find((p) => p.id === provider)?.label,
  };
};

const dirtyTabs = (changed) => new Set(changed.map(tabOfPath));

/**
 * Zieht Markierungen, Kurzfassungen, Speichern-Leiste und Seitenspalte nach einer Änderung des Entwurfs nach. Nur in
 * der eingehängten Ansicht; ohne DOM (Tests) passiert nichts.
 */
function refreshLive(ctx) {
  const view = mounted;
  if (!view?.root.isConnected || !view.root.classList) return;
  const state = ctx.store.get();
  const draft = draftOf(state);
  const changed = changedPaths(state.settings?.data, draft);
  const tabs = dirtyTabs(changed);
  for (const row of view.root.querySelectorAll("[data-path]")) row.classList.toggle("is-changed", changed.includes(row.dataset.path));
  const info = summaryInfo(state);
  for (const link of view.nav.querySelectorAll(".snav__item")) {
    link.classList.toggle("is-dirty", tabs.has(link.dataset.tab));
    const small = link.querySelector("small");
    if (small) small.textContent = tabSummary(link.dataset.tab, draft, info);
  }
  view.root.querySelector(".set__state")?.replaceWith(stateLine(changed));
  for (const node of view.root.querySelectorAll("[data-after]")) node.textContent = AFTER[node.dataset.after]?.(draft) ?? "";
  if (view.bar) {
    const count = view.bar.querySelector(".savebar__count");
    if (count && count.textContent !== String(changed.length)) {
      count.textContent = String(changed.length);
      if (changed.length > 0) replay(count, "bump");
    }
    const label = view.bar.querySelector(".savebar__label");
    if (label) label.textContent = changesLabel(changed.length);
    view.bar.classList.toggle("is-dirty", changed.length > 0);
    view.bar.classList.remove("is-saved");
    view.bar.classList.toggle("is-open", changed.length > 0 || state.settingsSave?.status === "error");
  }
  if (LIVE_ASIDES.has(view.tab)) {
    const aside = view.root.querySelector(".set__aside");
    aside?.replaceChildren(...asideCards(view.tab, state, ctx, { still: true }));
  }
}

const changesLabel = (count) => (count === 1 ? "Änderung nicht gespeichert" : "Änderungen nicht gespeichert");

// ---------- Rahmen: Navigation, Zustand, Speichern-Leiste ----------

function sideNav(active, state, changed) {
  const draft = draftOf(state);
  const tabs = dirtyTabs(changed);
  const info = summaryInfo(state);
  return el("nav", { class: "snav", "aria-label": "Einstellungen" },
    SETTINGS_TABS.map((tab) => el("a", {
      class: `snav__item${tabs.has(tab.id) ? " is-dirty" : ""}`,
      id: `set-tab-${tab.id}`,
      href: buildRoute("settings", tab.id),
      "data-tab": tab.id,
      "aria-current": tab.id === active ? "page" : null,
    },
    icon(tab.icon),
    el("b", {}, tab.label),
    el("small", {}, tabSummary(tab.id, draft, info)),
    el("i", { class: "snav__dot", "aria-hidden": "true" }))),
    el("i", { class: "snav__ink", "aria-hidden": "true" }));
}

function stateLine(changed) {
  const n = changed.length;
  return el("p", { class: "set__state", role: "status" },
    icon(n > 0 ? "edit" : "cloud_done"), n > 0 ? `${n} ungespeichert` : "Alles gespeichert");
}

function saveBar(state, ctx, changed) {
  const save = state.settingsSave;
  const saving = save?.status === "saving";
  const saved = save?.status === "saved" && changed.length === 0;
  const open = changed.length > 0 || saving || saved || save?.status === "error";
  return el("div", {
    class: `savebar${open ? " is-open" : ""}${saved ? " is-saved" : ""}${changed.length > 0 ? " is-dirty" : ""}`,
    role: "region", "aria-label": "Ungespeicherte Änderungen",
  },
  el("span", { class: "savebar__text" },
    el("span", { class: "savebar__count" }, String(changed.length)),
    el("span", { class: "savebar__label" }, changesLabel(changed.length))),
  el("button", { class: "button button--quiet", type: "button", disabled: saving, onclick: () => discardDraft(ctx) }, "Verwerfen"),
  el("button", { class: `button button--solid${saving ? " is-busy" : ""}`, type: "button", disabled: saving, onclick: () => saveSettings(ctx) },
    icon("save"), sprite("i-reel", "reel"), saving ? "Speichert …" : "Speichern"),
  saved ? el("span", { class: "savebar__done", role: "status" }, icon("check_circle"), "Gespeichert") : null);
}

// ---------- Bausteine ----------

const fieldId = (path) => `set-${path.replaceAll(".", "-")}`;

/** Eine Einstellung: Beschriftung und Erklärung links, Bedienelement rechts – immer auf derselben Linie. */
function row(path, label, hint, control, { changed = [], invalid = false, top = false, forId } = {}) {
  return el("div", {
    class: `set-row changed-mark${top ? " set-row--top" : ""}${invalid ? " set-row--invalid" : ""}${changed.includes(path) ? " is-changed" : ""}`,
    "data-path": path,
  },
  el("div", { class: "set-row__label" },
    el("label", { class: "set-row__name", for: forId === undefined ? fieldId(path) : forId }, label),
    hint ? el("small", {}, hint) : null),
  el("div", { class: "set-row__ctl" }, control));
}

/** Gruppe mit Überschrift; extra steht rechts in der Überschrift, lead darunter. */
function group(iconName, title, body, { extra, lead } = {}) {
  return el("section", { class: "group" },
    el("h2", {}, icon(iconName), el("span", {}, title), extra ? el("span", { class: "group__extra" }, extra) : null),
    lead ? el("p", { class: "group__lead" }, lead) : null,
    body);
}

function textInput(ctx, draft, path, { type = "text", placeholder, list, invalid, label } = {}) {
  return el("input", {
    type, id: fieldId(path), value: getPath(draft, path) ?? "", placeholder, list, "aria-label": label,
    autocomplete: "off", spellcheck: "false", "aria-invalid": invalid ? "true" : null,
    oninput: (event) => edit(ctx, path, event.target.value),
  });
}

const numberSpec = (path) => Object.values(NUMBER_FIELDS).flat().find((spec) => spec.path === path);

/** Zahl mit Schritten zu einem Feld aus NUMBER_FIELDS; after zeigt, was daraus folgt. */
function numberRow(ctx, draft, path, label, hint, { step = 1, unit, changed, invalidPaths }) {
  const spec = numberSpec(path);
  const invalid = invalidPaths.has(path);
  return row(path, label, hint, [
    stepper({ id: fieldId(path), value: getPath(draft, path), min: spec.min, max: spec.max, step, unit, label, invalid, onInput: editNumber(ctx, spec) }),
    AFTER[path] ? el("span", { class: "set-row__after", "data-after": path }, AFTER[path](draft)) : null,
  ], { changed, invalid });
}

function message(notice) {
  if (!notice) return null;
  return el("p", { class: `msg msg--${notice.kind}`, role: notice.kind === "error" ? "alert" : "status" },
    icon(notice.kind === "error" ? "error_outline" : "check_circle"), el("span", {}, notice.text));
}

function errorList(errors) {
  return el("div", { class: "msg msg--error", role: "alert" },
    icon("error_outline"),
    el("div", {},
      el("p", {}, "Nicht gespeichert – bitte prüfen:"),
      el("ul", {}, errors.map((e) => el("li", {},
        e.message,
        e.path ? [" ", el("a", { href: buildRoute("settings", tabOfPath(e.path)) }, `(${SETTINGS_TABS.find((t) => t.id === tabOfPath(e.path))?.label})`)] : null)))));
}

const card = (iconName, title, body, { ink = false, still = false } = {}) =>
  el("div", { class: `set-card${ink ? " set-card--ink" : ""}${still ? " is-still" : ""}` },
    el("h3", {}, icon(iconName), title), body);

const facts = (pairs) => el("dl", { class: "set-facts" }, pairs.map(([k, v]) => el("div", {}, el("dt", {}, k), el("dd", {}, v))));

const okMark = () => svg("svg", { class: "ok-icon", viewBox: "0 0 24 24", "aria-hidden": "true" },
  svg("circle", { cx: 12, cy: 12, r: 10, fill: "none", stroke: "#e8541c", "stroke-width": 2.2 }),
  svg("path", { d: "M7 12.5l3.4 3.4L17 9", fill: "none", stroke: "currentColor", "stroke-width": 2.4 }));

// ---------- Inhalt der Bereiche ----------

function panelContent(tab, state, ctx, changed) {
  const lead = LEADS[tab] ? el("p", { class: "set__lead" }, LEADS[tab]) : null;
  if (tab === "about") return [message(state.settingsMessage), renderAbout(state, ctx)];
  if (tab === "access") return [lead, message(state.settingsMessage), accessGroup(state, ctx)];

  const loadable = state.settings;
  const draft = draftOf(state);
  if (!draft) {
    if (loadable?.status === "error") {
      return errorState(`Einstellungen nicht verfügbar: ${loadable.error.message}`, { label: "Erneut versuchen", run: () => loadSettings(ctx) });
    }
    return loadingState("Lade Einstellungen …");
  }
  const save = state.settingsSave;
  const invalidPaths = new Set((save?.status === "error" ? save.errors : []).map((e) => e.path).filter(Boolean));
  const opts = { changed, invalidPaths };
  const groups = {
    general: generalGroups, schedule: scheduleGroups, overview: overviewGroups, episode: episodeGroups, claude: claudeGroups, speech: speechGroups, telegram: telegramGroups,
    limits: limitGroups,
  }[tab](ctx, draft, state, opts);
  return [
    lead,
    message(state.settingsMessage),
    save?.status === "error" ? errorList(save.errors) : null,
    // Eigene Formulare (Token, Knöpfe) stehen außerhalb des Einstellungsformulars.
    tab === "telegram" ? telegramConnection(state, ctx, draft) : null,
    el("form", { class: "set__form", novalidate: true, onsubmit: (event) => { event.preventDefault(); saveSettings(ctx); } }, groups),
    tab === "speech" ? pronunciationGroup(state, ctx) : null,
  ];
}

function generalGroups(ctx, draft, state, { changed, invalidPaths }) {
  const pick = state.folderPick;
  const texts = systemTexts(platformOf(state.version));
  const sw = (path, label) => switchControl({ id: fieldId(path), checked: getPath(draft, path) === true, label, onChange: (value) => edit(ctx, path, value) });
  return [
    group("power_settings_new", "Betrieb", [
      row("enabled", "Mitschnitt aktiv", "Aus heißt: keine Läufe nach Zeitplan. Archiv und Player bleiben nutzbar.", sw("enabled", "Mitschnitt aktiv"), { changed }),
      row("autostart", texts.autostart, "Startet Mitschnitt beim Anmelden im Hintergrund.", sw("autostart", texts.autostart), { changed }),
    ]),
    group("palette", "Darstellung", [
      row("cassette3d", "Kassettenansicht", "2D zeigt flache Kassetten und entlastet Grafikkarte und Speicher, falls die App ruckelt. Wirkt nach dem Speichern.",
        segment({ value: draft.cassette3d === false ? "2d" : "3d", options: CASSETTE_VIEWS, ariaLabel: "Kassettenansicht", onChange: (value) => edit(ctx, "cassette3d", value === "3d") }),
        { changed, forId: null }),
      row("materialMode", "Material-Ansicht", "Kassette und Spieler mit Farbe und Licht statt als reine Tintenzeichnung. Nur in der 3D-Ansicht; wirkt nach dem Speichern.",
        sw("materialMode", "Material-Ansicht"), { changed }),
    ]),
    group("folder", "Ablage",
      row("outputFolder", "Ausgabeordner",
        pick?.status === "error" ? `Ordnerauswahl nicht möglich: ${pick.error.message} Den Pfad kannst du auch eintippen.`
          : "Jede fertige Folge wird zusätzlich als MP3 hierhin kopiert. Der Ordner muss existieren; leer heißt: keine Kopie.",
        [
          framed(textInput(ctx, draft, "outputFolder", { placeholder: "leer = keine Kopie", invalid: invalidPaths.has("outputFolder") }), { lead: "folder" }),
          el("button", { class: `button${pick?.status === "loading" ? " is-busy" : ""}`, type: "button", disabled: pick?.status === "loading", onclick: () => pickOutputFolder(ctx) },
            icon("folder_open"), sprite("i-reel", "reel"), pick?.status === "loading" ? "Wählen …" : "Ordner wählen"),
        ], { changed, invalid: invalidPaths.has("outputFolder"), top: true })),
  ];
}

/** Zeile mit den Wochentagen eines Zeitplans (path z. B. "schedule.days"). */
function daysRow(ctx, draft, path, { changed, invalidPaths }) {
  const days = getPath(draft, path) ?? [];
  return row(path, "Wochentage", "Mindestens ein Tag.",
    chips(DAYS.map((day) => ({ value: day.id, label: day.label, checked: days.includes(day.id) })), {
      ariaLabel: "Wochentage",
      onChange: (value, checked) => {
        ctx.store.set((s) => {
          const current = draftOf(s);
          return { settingsDraft: setPath(current, path, toggleDay(getPath(current, path), value, checked)) };
        });
        refreshLive(ctx);
      },
    }), { changed, invalid: invalidPaths.has(path), forId: null });
}

function overviewGroups(ctx, draft, state, opts) {
  const { changed, invalidPaths } = opts;
  return [
    group("event_repeat", "Zeitplan", [
      row("overview.enabled", "Nach Zeitplan aktualisieren", "Aus heißt: nur noch von Hand und mit jeder Folge.",
        switchControl({ id: fieldId("overview.enabled"), checked: getPath(draft, "overview.enabled") !== false, label: "Nach Zeitplan aktualisieren", onChange: (value) => edit(ctx, "overview.enabled", value) }), { changed }),
      daysRow(ctx, draft, "overview.days", opts),
      row("overview.time", "Beginn", "Ein verpasster Termin wird einmal nachgeholt. Läuft gerade eine Folge, entfällt er.",
        framed(textInput(ctx, draft, "overview.time", { type: "time", invalid: invalidPaths.has("overview.time") }), { unit: "Uhr", cls: "in--time" }),
        { changed, invalid: invalidPaths.has("overview.time") }),
    ]),
    group("speed", "Umfang", [
      numberRow(ctx, draft, "overview.maxItems", "Meldungen je Kanal", "So viele zeigt der Überblick höchstens. Je Kanal unter „Themen“ einstellbar.", opts),
      numberRow(ctx, draft, "overview.maxClassificationsPerDay", "Einordnungen je Tag", "So viele neue Meldungen ordnet das kleine Modell höchstens ein. Der Rest wartet auf den nächsten Lauf; 0 heißt: nur sammeln.", { ...opts, step: 50 }),
    ]),
  ];
}

function scheduleGroups(ctx, draft, state, opts) {
  const { changed, invalidPaths } = opts;
  return [
    group("event_repeat", "Rhythmus", [
      daysRow(ctx, draft, "schedule.days", opts),
      row("schedule.time", "Folge fertig um", "Zu dieser Uhrzeit liegt die Folge bereit.",
        framed(textInput(ctx, draft, "schedule.time", { type: "time", invalid: invalidPaths.has("schedule.time") }), { unit: "Uhr", cls: "in--time" }),
        { changed, invalid: invalidPaths.has("schedule.time") }),
      numberRow(ctx, draft, "schedule.leadMinutes", "Vorlauf", "So viel früher beginnt der Lauf, damit die Folge pünktlich fertig ist.", { ...opts, step: 5, unit: "min" }),
    ]),
  ];
}

function episodeGroups(ctx, draft, state, opts) {
  const { changed } = opts;
  const score = numberSpec("minScore");
  return [
    group("filter_list", "Auswahl der Themen", [
      numberRow(ctx, draft, "maxTopics", "Themen je Folge", "So viele Meldungen vertieft eine Folge höchstens.", opts),
      numberRow(ctx, draft, "maxBriefs", "Kurzmeldungen je Kanal", "Ein bis zwei Sätze nach den vertieften Meldungen; 0 schaltet sie ab. Je Kanal unter „Themen“ einstellbar.", opts),
      numberRow(ctx, draft, "showcaseSlots", "Plätze für Projekt-Vorstellungen", "Höchstens so viele wie Themen.", opts),
      row("minScore", "Mindestpunktzahl", "Neuigkeiten darunter fallen weg. Höher heißt: strenger.",
        slider({ id: fieldId("minScore"), value: getPath(draft, "minScore"), min: score.min, max: score.max, label: "Mindestpunktzahl", onInput: (value) => edit(ctx, "minScore", value) }),
        { changed }),
      numberRow(ctx, draft, "freshnessDays", "Höchstalter", "Ältere Neuigkeiten werden nicht mehr aufgenommen.", { ...opts, unit: "Tage" }),
    ]),
    group("timer", "Länge", [
      numberRow(ctx, draft, "maxDialogueSeconds", "Dialog höchstens", null, { ...opts, step: 30, unit: "s" }),
      numberRow(ctx, draft, "maxClosingSeconds", "Schlussblock höchstens", "Zusammenfassung und Ausblick am Ende.", { ...opts, step: 15, unit: "s" }),
      numberRow(ctx, draft, "maxEpisodeChars", "Zeichen je Folge höchstens", "Deckel für die Vertonung; bei ElevenLabs etwa die Credits.", { ...opts, step: 100 }),
    ]),
  ];
}

const MODEL_OPTIONS = MODEL_SUGGESTIONS.map((id) => ({ id, label: id[0].toUpperCase() + id.slice(1) }));

function claudeGroups(ctx, draft, state, { changed, invalidPaths }) {
  const profiles = profileNames(state.claudeProfiles?.data);
  return [
    group("account_circle", "Konto", [
      row("claude.profile", "Konto", "„standard“ oder ein MCACC-Profil unter ~/.mcacc/profiles.",
        [framed(textInput(ctx, draft, "claude.profile", { list: "claude-profiles", placeholder: "standard" }), { lead: "account_circle" }),
          el("datalist", { id: "claude-profiles" }, profiles.map((name) => el("option", { value: name })))], { changed }),
      row("claude.executablePath", "Pfad zu claude", "Nur nötig, wenn claude nicht im PATH liegt.",
        framed(textInput(ctx, draft, "claude.executablePath", { placeholder: "leer = Suche im PATH" }), { lead: "terminal" }), { changed }),
    ]),
    group("schema", "Modelle je Schritt",
      MODEL_STEPS.map((step) => {
        const path = `models.${step.id}`;
        return row(path, step.label, step.hint,
          segment({ value: getPath(draft, path), options: MODEL_OPTIONS, small: true, ariaLabel: `Modell für ${step.label}`, onChange: (value) => edit(ctx, path, value) }),
          { changed, invalid: invalidPaths.has(path), forId: null });
      }),
      { extra: "schneller ← → gründlicher" }),
  ];
}

function profileNames(data) {
  const items = Array.isArray(data) ? data : data?.items ?? data?.profiles ?? [];
  return items.map((item) => (typeof item === "string" ? item : item?.key ?? item?.name)).filter((name) => typeof name === "string" && name.length > 0);
}

/** Auswahlkachel wie in der Ersteinrichtung: Kästchen mit Haken, Name, eine Zeile Erklärung. */
function choice(name, value, label, text, checked, onchange) {
  const id = `${name}-${value}`;
  return el("label", { class: "choice", for: id },
    el("input", { id, type: "radio", name, value, checked, onchange }),
    el("span", { class: "choice__mark", "aria-hidden": "true" }, sprite("i-check", null)),
    el("span", { class: "choice__name" }, label),
    text ? el("span", { class: "choice__text" }, text) : null);
}

/** Eine der beiden Stimmen: ElevenLabs-Stimme aus dem Konto (oder Voice-ID), darunter die Windows-Stimme als Ersatz. */
function voiceCard(ctx, draft, letter, role, voices, invalidPaths, changed, texts) {
  const path = `speech.voice${letter}`;
  const current = getPath(draft, path) ?? "";
  const invalid = invalidPaths.has(path);
  const options = voiceOptions(voices, current);
  const idInput = textInput(ctx, draft, path, { invalid, placeholder: "Voice-ID aus ElevenLabs", label: `Voice-ID Stimme ${letter}` });
  let eleven;
  if (options.length === 0 || !voices) {
    eleven = [framed(idInput), el("small", { class: "voice__hint" }, "Voice-ID aus ElevenLabs.")];
  } else {
    const picker = el("select", {
      class: "input", "aria-label": `ElevenLabs-Stimme ${letter} auswählen`, "data-voice-select": path,
      onchange: (event) => {
        idInput.value = event.target.value;
        edit(ctx, path, event.target.value);
      },
    }, current ? null : el("option", { value: "", selected: true }, "Stimme wählen …"),
    options.map((option) => el("option", { value: option.id, selected: option.id === current }, option.label)));
    eleven = [picker, disclosure("Voice-ID von Hand", framed(idInput))];
  }
  const windowsPath = `speech.windowsVoice${letter}`;
  return el("div", { class: `voice changed-mark${changed.includes(path) || changed.includes(windowsPath) ? " is-changed" : ""}`, "data-path": path },
    el("div", { class: "voice__head" },
      el("span", { class: "voice__letter", "aria-hidden": "true" }, letter),
      el("div", {}, el("b", {}, `Stimme ${letter}`), el("small", {}, role))),
    el("span", { class: "voice__label" }, "ElevenLabs"),
    eleven,
    texts.hasSystemVoice ? [
      el("label", { class: "voice__label", for: fieldId(windowsPath) }, texts.fallbackProvider),
      framed(textInput(ctx, draft, windowsPath, { placeholder: letter === "A" ? "leer = erste deutsche Stimme" : "leer = zweite deutsche Stimme" })),
    ] : null);
}

function voiceListExtra(ctx, voices) {
  const reload = el("button", { class: "textlink", type: "button", disabled: voices?.status === "loading", "data-action": "voices-reload",
    onclick: () => ctx.actions.loadElevenVoices?.() }, "neu laden");
  if (voices?.status === "loading") return ["Lade Stimmen …"];
  if (voices?.status === "error") return [`Stimmenliste nicht verfügbar: ${voices.error.message} · `, reload];
  if (voices?.data) {
    const count = voices.data.items?.length ?? 0;
    return [`${count} ${count === 1 ? "Stimme" : "Stimmen"} im Konto · `, reload];
  }
  return [reload];
}

function speechGroups(ctx, draft, state, { changed, invalidPaths }) {
  const voices = state.elevenVoices;
  const texts = systemTexts(platformOf(state.version));
  const provider = getPath(draft, "speech.provider");
  const choiceText = { elevenlabs: "Natürliche Stimmen, kostet Credits.", windows: texts.fallbackChoice };
  return [
    group("settings_voice", "Dienst",
      el("fieldset", { class: `choices changed-mark${changed.includes("speech.provider") ? " is-changed" : ""}`, "data-path": "speech.provider" },
        el("legend", { class: "visually-hidden" }, "Dienst"),
        el("div", { class: "choice-tiles" }, SPEECH_PROVIDERS.map((p) => choice("speech-provider", p.id, p.id === "windows" ? texts.fallbackProvider : p.label,
          choiceText[p.id], provider === p.id, (event) => event.target.checked && edit(ctx, "speech.provider", p.id))))),
      { lead: texts.fallbackNote }),
    group("group", "Stimmen",
      el("div", { class: "voices" },
        voiceCard(ctx, draft, "A", "erklärt", voices?.data, invalidPaths, changed, texts),
        voiceCard(ctx, draft, "B", "hinterfragt", voices?.data, invalidPaths, changed, texts)),
      { extra: voiceListExtra(ctx, voices) }),
    group("tune", "Sprechweise",
      row("speech.style", "Wie lebendig", "Gilt für ElevenLabs.",
        segment({ value: getPath(draft, "speech.style"), ariaLabel: "Sprechweise", onChange: (value) => edit(ctx, "speech.style", value),
          options: SPEECH_STYLES.map((s) => ({ ...s, icon: { lively: "bolt", natural: "record_voice_over", neutral: "remove" }[s.id] })) }),
        { changed, forId: null })),
  ];
}

function limitGroups(ctx, draft, state, opts) {
  const { changed, invalidPaths } = opts;
  const usd = numberSpec("limits.xUsdPerMonth");
  const warn = numberSpec("limits.warnAtPercent");
  return [
    group("graphic_eq", "ElevenLabs", numberRow(ctx, draft, "limits.elevenLabsCreditsPerMonth", "Credits je Monat", null, { ...opts, step: 1000, unit: "Credits" })),
    group("alternate_email", "X", [
      row("limits.xUsdPerMonth", "Budget je Monat", null,
        framed(el("input", {
          type: "number", id: fieldId(usd.path), value: getPath(draft, usd.path) ?? "", min: usd.min, step: usd.step,
          "aria-invalid": invalidPaths.has(usd.path) ? "true" : null, oninput: (event) => editNumber(ctx, usd)(event.target.value),
        }), { unit: "USD", cls: "in--short" }), { changed, invalid: invalidPaths.has(usd.path) }),
      numberRow(ctx, draft, "xApi.maxPostsPerSource", "Posts je Quelle", null, { ...opts, step: 5 }),
      numberRow(ctx, draft, "xApi.maxPostsPerRun", "Posts je Lauf", null, { ...opts, step: 25 }),
    ]),
    group("notifications", "Warnung",
      row(warn.path, "Warnen ab", "Anteil des Monatslimits.",
        slider({ id: fieldId(warn.path), value: getPath(draft, warn.path), min: warn.min, max: warn.max, unit: " %", label: "Warnen ab", onInput: (value) => edit(ctx, warn.path, value) }),
        { changed })),
  ];
}

// ---------- Stimmen: Aussprache ----------

function pronunciationGroup(state, ctx) {
  const loadable = state.pronunciations;
  const items = loadable?.data?.items;
  let content;
  if (!items) {
    content = loadable?.status === "error"
      ? errorState(`Aussprache-Liste nicht verfügbar: ${loadable.error.message}`, { label: "Erneut versuchen", run: () => loadPronunciations(ctx) })
      : loadingState("Lade Aussprache-Liste …");
  } else {
    content = el("table", { class: "pron" },
      el("thead", {}, el("tr", {}, el("th", { class: "pron__term" }, "Begriff"), el("th", {}, "Gesprochen als"), el("th", { class: "pron__on" }, "Aktiv"), el("th", { class: "pron__act" }, ""))),
      el("tbody", {}, items.map((item) => pronunciationRow(item, ctx)), addPronunciationRow(ctx)));
  }
  return group("spellcheck", "Aussprache", [items?.length === 0 ? emptyState("Noch keine Einträge – unten hinzufügen.") : null, content], {
    extra: items ? `${items.length} ${items.length === 1 ? "Eintrag" : "Einträge"}` : null,
    lead: "Begriffe, die die Stimmen anders sprechen sollen. Gilt nur für die Vertonung; Skript und Anzeige bleiben unverändert. Änderungen hier gelten sofort.",
  });
}

function pronunciationRow(item, ctx) {
  const term = el("input", { type: "text", value: item.term, maxlength: 100, "aria-label": `Begriff ${item.term}` });
  const spoken = el("input", { type: "text", value: item.spoken, maxlength: 100, "aria-label": `Sprechform von ${item.term}` });
  let enabled = item.enabled;
  const update = () => changePronunciation(ctx, "pronunciations.update",
    { id: item.id, term: term.value, spoken: spoken.value, enabled }, `Aussprache „${term.value}“ gespeichert.`);
  term.addEventListener("change", update);
  spoken.addEventListener("change", update);
  return el("tr", {},
    el("td", {}, framed(term)),
    el("td", {}, framed(spoken)),
    el("td", {}, checkBox({ checked: item.enabled, ariaLabel: `${item.term} aktiv`, onChange: (checked) => { enabled = checked; update(); } })),
    el("td", { class: "pron__act" },
      el("button", {
        class: "button button--danger button--icon", type: "button", "aria-label": `${item.term} löschen`,
        onclick: () => globalThis.confirm?.(`Aussprache „${item.term}“ löschen?`)
          && changePronunciation(ctx, "pronunciations.delete", { id: item.id }, `Aussprache „${item.term}“ gelöscht.`),
      }, icon("delete"))));
}

function addPronunciationRow(ctx) {
  const term = el("input", { type: "text", maxlength: 100, placeholder: "z. B. Claude", "aria-label": "Neuer Begriff" });
  const spoken = el("input", { type: "text", maxlength: 100, placeholder: "z. B. Klohd", "aria-label": "Neue Sprechform" });
  return el("tr", { class: "pron__add" },
    el("td", {}, framed(term)),
    el("td", {}, framed(spoken)),
    el("td", { colspan: 2, class: "pron__act" },
      el("button", {
        class: "button", type: "button",
        onclick: () => changePronunciation(ctx, "pronunciations.add", { term: term.value, spoken: spoken.value }, `Aussprache „${String(term.value ?? "").trim()}“ hinzugefügt.`),
      }, icon("add"), "Hinzufügen")));
}

// ---------- Zugänge ----------

function accessGroup(state, ctx) {
  const loadable = state.secrets;
  const items = loadable?.data?.items;
  if (!items) {
    if (loadable?.status === "error") {
      return errorState(`Zugänge nicht verfügbar: ${loadable.error.message}`, { label: "Erneut versuchen", run: () => loadSecrets(ctx) });
    }
    return loadingState("Lade Zugänge …");
  }
  const fresh = changedSecret;
  changedSecret = null;
  return group("key", "Dienste", items.map((entry) => secretRow(entry, ctx, entry.service === fresh)));
}

function secretRow(entry, ctx, fresh) {
  const input = el("input", {
    type: "password", id: `secret-${entry.service}`, autocomplete: "off", spellcheck: "false",
    placeholder: entry.isSet ? "Neuer Wert ersetzt den alten" : "Wert eingeben",
  });
  const status = badge(secretStatusLabel(entry));
  if (fresh) status.setAttribute("class", `${status.getAttribute("class")} is-new`);
  return el("form", { class: "secret", onsubmit: (event) => { event.preventDefault(); setSecret(ctx, entry.service, entry.label, input); } },
    el("div", { class: "set-row__label" },
      el("label", { class: "set-row__name", for: `secret-${entry.service}` }, entry.label),
      entry.hint ? el("small", {}, entry.hint) : null),
    el("span", { class: "secret__state" }, status),
    el("div", { class: "secret__ctl" },
      framed(input, { lead: "key" }),
      el("button", { class: "button", type: "submit" }, icon("key"), entry.isSet ? "Ersetzen" : "Hinterlegen"),
      entry.isSet ? el("button", { class: "button button--danger button--icon", type: "button", "aria-label": `${entry.label} entfernen`, title: "Entfernen",
        onclick: () => clearSecret(ctx, entry.service, entry.label) }, icon("delete"), el("span", { class: "visually-hidden" }, "Entfernen")) : null));
}

function telegramConnection(state, ctx, draft) {
  const plan = telegramPlan(draft.telegram);
  const entry = state.secrets?.data?.items?.find((item) => item.service === "telegram");
  const busy = state.telegram?.status === "busy" ? state.telegram.action : null;
  const action = (name, iconName, label, run, { danger = false, disabled = false } = {}) =>
    el("button", { class: `button${danger ? " button--danger" : ""}${busy === name ? " is-busy" : ""}`, type: "button", disabled: Boolean(busy) || disabled, onclick: () => run(ctx) },
      icon(iconName), busy === name ? "Einen Moment …" : label);
  const fresh = changedSecret === "telegram";
  if (fresh) changedSecret = null;
  return group("send", "Verbindung", [
    el("div", { class: "tg-cta" },
      el("p", {},
        el("b", {}, plan.connected ? "Anleitung" : "Neu bei Telegram-Bots?"),
        el("small", {}, plan.connected
          ? "Nachlesen, wie der Bot eingerichtet ist, oder einen neuen verbinden."
          : "Die Anleitung führt in fünf Schritten mit Bildern vom eigenen Bot bis zum verbundenen Chat.")),
      el("button", { class: `button${plan.connected ? " button--secondary" : " button--solid"}`, id: "tg-guide-open", type: "button", onclick: () => openGuide(ctx) },
        icon("menu_book"), "Anleitung öffnen")),
    entry ? secretRow(entry, ctx, fresh)
      : state.secrets?.status === "error" ? errorState(`Zugänge nicht verfügbar: ${state.secrets.error.message}`, { label: "Erneut versuchen", run: () => loadSecrets(ctx) })
        : loadingState("Lade Zugänge …"),
    el("div", { class: "set-row" },
      el("div", { class: "set-row__label" },
        el("span", { class: "set-row__name" }, "Chat"),
        el("small", {}, plan.connected
          ? `Verbunden mit ${plan.chat}. Folgen gehen nur in diesen Chat.`
          : "Schreib deinem Bot in Telegram /start und übernimm dann den Chat.")),
      el("div", { class: "set-row__ctl" }, plan.connected
        ? [action("test", "chat", "Testnachricht", testTelegram), action("disconnect", "link_off", "Trennen", disconnectTelegram, { danger: true })]
        : action("connect", "link", "Chat verbinden", connectTelegram, { disabled: !entry?.isSet }))),
  ]);
}

/** Öffnet die Anleitung „Telegram einrichten“; ohne Token beginnt sie vorn, mit Token beim Verbinden. */
function openGuide(ctx) {
  const tokenSet = () => Boolean(ctx.store.get().secrets?.data?.items?.find((item) => item.service === "telegram")?.isSet);
  const connection = () => {
    const plan = telegramPlan(draftOf(ctx.store.get())?.telegram);
    return { connected: plan.connected, chat: plan.chat };
  };
  return openTelegramGuide({
    tokenSet,
    connection,
    async saveToken(value) {
      const entry = await ctx.bridge.request("secrets.set", { service: "telegram", value });
      changedSecret = "telegram";
      replaceSecret(ctx, entry);
    },
    setUpProfile: () => ctx.bridge.request("telegram.profile", undefined, { timeoutMs: TELEGRAM_TIMEOUT_MS }),
    async connect() {
      const status = await ctx.bridge.request("telegram.connect", undefined, { timeoutMs: TELEGRAM_TIMEOUT_MS });
      applyTelegram(ctx, status);
      return status;
    },
  }, { start: guideStart({ tokenSet: tokenSet(), connected: connection().connected }), returnFocus: "#tg-guide-open" });
}

// ---------- Seitenspalte ----------

/** Bereiche, deren Seitenspalte nur aus dem Entwurf folgt und deshalb beim Tippen mitläuft. */
const LIVE_ASIDES = new Set(["general", "schedule", "overview", "episode", "telegram", "limits"]);

function asideCards(tab, state, ctx, { still = false } = {}) {
  const draft = draftOf(state);
  const o = { still };
  switch (tab) {
    case "general": {
      if (!draft) return [];
      const next = draft.enabled ? nextRuns(draft.schedule, new Date(), 1)[0] : null;
      return [card("radio_button_checked", "Zustand", facts([
        ["Läufe nach Zeitplan", draft.enabled ? "An" : "Aus"],
        ["Nächste Folge", next ? `${next.day} ${next.date}, ${next.time}` : "–"],
        ["Ausgabeordner", String(draft.outputFolder ?? "").trim() ? "gesetzt" : "keine Kopie"],
        ["Kassette", cassetteViewText(draft)],
      ]), o)];
    }
    case "schedule": {
      if (!draft) return [];
      const days = draft.schedule?.days ?? [];
      const start = startTime(draft.schedule);
      const runs = nextRuns(draft.schedule, new Date(), 3);
      return [card("calendar_month", "Diese Woche", [
        el("div", { class: "week", "aria-hidden": "true" }, DAYS.map((d) => el("div", { class: days.includes(d.id) ? "on" : null }, d.label, el("i", {})))),
        runs.length ? el("ul", { class: "runs" }, runs.map((r) => el("li", {}, el("b", {}, `${r.day} ${r.date}`), el("span", {}, `Start ${start} · fertig ${r.time}`))))
          : el("p", { class: "muted" }, "Kein Lauf geplant."),
      ], o)];
    }
    case "overview": {
      if (!draft) return [];
      const runs = draft.enabled && draft.overview?.enabled !== false ? nextRuns(draft.overview, new Date(), 3) : [];
      return [card("newspaper", "Nächste Termine", runs.length
        ? el("ul", { class: "runs" }, runs.map((r) => el("li", {}, el("b", {}, `${r.day} ${r.date}`), el("span", {}, `Start ${r.time}`))))
        : el("p", { class: "muted" }, draft.enabled ? "Nach Zeitplan abgeschaltet." : "Hauptschalter ist aus."), o)];
    }
    case "episode": {
      if (!draft) return [];
      const seconds = (Number(draft.maxDialogueSeconds) || 0) + (Number(draft.maxClosingSeconds) || 0);
      return [card("graphic_eq", "So wird die Folge", [
        el("p", { class: "big" }, `≈ ${Math.round(seconds / 60)} min`),
        facts([
          ["Themen", `bis ${draft.maxTopics}`],
          ["davon Projekte", `bis ${Math.min(Number(draft.showcaseSlots) || 0, Number(draft.maxTopics) || 0)}`],
          ["Dialog + Schluss", minutesText(seconds)],
          ["Neuigkeiten", `ab ${draft.minScore} Punkten, ≤ ${draft.freshnessDays} Tage`],
        ]),
      ], { ...o, ink: true })];
    }
    case "claude": return [claudeCard(state, ctx)];
    case "telegram": {
      if (!draft) return [];
      const plan = telegramPlan(draft.telegram);
      return [card("send", "Was ankommt", facts([
        ["Chat", plan.chat],
        ["Senden", plan.mode],
        ["Inhalt", plan.connected ? plan.content : "–"],
      ]), o)];
    }
    case "speech": return [previewCard(state, ctx)];
    case "access": {
      const mac = platformOf(state.version) === "macos";
      return [card("lock", "Sicher gespeichert", el("p", {}, mac
        ? "Im Schlüsselbund von macOS. Mitschnitt zeigt einen Schlüssel nie wieder an."
        : "Verschlüsselt mit Windows (DPAPI) im Benutzerprofil. Mitschnitt zeigt einen Schlüssel nie wieder an."))];
    }
    case "limits": return [usageCard(state, draft, o)];
    default: return [];
  }
}

function claudeCard(state, ctx) {
  const check = state.claudeCheck;
  const busy = check?.status === "loading";
  let result = el("p", { class: "muted" }, "Prüft, ob claude mit dem Konto antwortet. Dauert bis zu zwei Minuten.");
  if (busy) result = el("p", { class: "check-line", role: "status" }, "Prüfe Claude … (bis zu zwei Minuten)");
  else if (check?.status === "error") result = el("p", { class: "check-line check-line--error", role: "alert" }, icon("error_outline"), `Prüfung nicht möglich: ${check.error.message}`);
  else if (check?.status === "ready") {
    const outcome = claudeCheckText(check.data);
    result = el("p", { class: `check-line check-line--${outcome.ok ? "ok" : "error"}`, role: outcome.ok ? "status" : "alert" },
      outcome.ok ? okMark() : icon("error_outline"), outcome.text);
  }
  return card("verified", "Prüfung", [
    result,
    el("button", { class: `button${busy ? " is-busy" : ""}`, type: "button", disabled: busy, onclick: () => checkClaude(ctx) },
      icon("verified"), sprite("i-reel", "reel"), busy ? "Prüft …" : check?.status === "ready" ? "Erneut prüfen" : "Prüfen"),
  ]);
}

function previewCard(state, ctx) {
  const preview = state.preview;
  const busy = preview?.status === "loading";
  const audioUrl = preview?.status === "ready" ? safeMediaUrl(preview.data?.audioUrl) : null;
  return card("play_circle", "Hörprobe", [
    el("form", { class: "preview", onsubmit: (event) => { event.preventDefault(); previewSpeech(ctx); } },
      framed(el("input", {
        type: "text", maxlength: 200, "aria-label": "Text der Hörprobe", value: state.previewText ?? DEFAULT_PREVIEW_TEXT,
        oninput: (event) => ctx.store.set({ previewText: event.target.value }),
      })),
      el("button", { class: `button button--solid${busy ? " is-busy" : ""}`, type: "submit", disabled: busy },
        icon("play_arrow"), sprite("i-reel", "reel"), busy ? "Erzeuge Probe …" : "Probe anhören")),
    preview?.status === "error" ? el("p", { class: "check-line check-line--error", role: "alert" }, icon("error_outline"), preview.error.message) : null,
    audioUrl ? el("audio", { class: "preview__audio", controls: true, autoplay: true, src: audioUrl }) : null,
    audioUrl && preview.data.credits > 0 ? el("p", { class: "muted" }, `${preview.data.credits} ElevenLabs-Credits verbraucht`) : null,
    el("p", { class: "muted" }, "Spricht mit Stimme A und B und der Aussprache-Liste. Kostet bei ElevenLabs Credits."),
  ]);
}

/** Verbrauch des laufenden Monats, wenn er geladen ist. */
const currentUsage = (report) => (report && report.month === report.currentMonth ? report : null);

function usageCard(state, draft, o) {
  const report = currentUsage(state.usage?.data);
  if (!report) {
    return card("data_usage", "Dieser Monat", state.usage?.status === "error"
      ? el("p", { class: "muted" }, `Verbrauch nicht verfügbar: ${state.usage.error.message}`)
      : el("p", { class: "muted" }, "Lade Verbrauch …"), o);
  }
  const warn = Number(getPath(draft, "limits.warnAtPercent")) || 0;
  return card("data_usage", monthLabel(report.month), [
    report.services.map((service) => el("div", { class: "meter" },
      el("div", { class: "meter__top" }, el("span", {}, serviceLabel(service.service)), el("span", {}, percentText(service.percent))),
      cssVars(el("div", { class: "meter__track" }, el("i", {}), el("b", {})), { "--p": `${meterWidth(service.percent)}%`, "--m": `${Math.min(100, Math.max(0, warn))}%` }),
      el("span", { class: "muted" }, `${formatAmount(service.used, service.unit)} von ${formatAmount(service.limit, service.unit)}`))),
    el("p", { class: "muted" }, `Gestrichelt: Warnschwelle ${warn} %.`),
  ], o);
}
