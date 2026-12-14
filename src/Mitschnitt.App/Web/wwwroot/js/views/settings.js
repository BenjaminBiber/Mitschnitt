// Einstellungen mit Reitern aus contracts/ui-contract.md: Allgemein · Zeitplan · Folge · Claude · Stimmen · Zugänge · Limits · Über/Updates.
// Der Entwurf liegt in state.settingsDraft und zeichnet die Ansicht beim Tippen nicht neu; erst Speichern prüft und schreibt.
// Schlüssel gehen nur Richtung App; zurück kommt je Dienst nur „hinterlegt ja/nein“.
import { el, icon, badge, emptyState, loadingState, errorState } from "../ui.js";
import { buildRoute } from "../router.js";
import { safeMediaUrl } from "../episode-format.js";
import { renderAbout } from "./about.js";
import { platformOf, systemTexts } from "../platform.js";
import {
  SETTINGS_TABS, DAYS, MODEL_STEPS, MODEL_SUGGESTIONS, SPEECH_STYLES, SPEECH_PROVIDERS, NUMBER_FIELDS,
  settingsTab, getPath, setPath, parseNumber, toggleDay, validateSettings, tabOfPath, serverErrors, isDirty,
  secretStatusLabel, claudeCheckText, voiceOptions,
} from "../settings-form.js";

const FORM_TABS = new Set(["general", "schedule", "episode", "claude", "speech", "limits"]);
const DEFAULT_PREVIEW_TEXT = "Hallo, das ist eine Hörprobe für Mitschnitt. Klingt das gut?";
// Anfragen der Ersteinrichtung; antwortet die App darauf nicht, soll die Ansicht nicht lange warten.
const QUICK_TIMEOUT_MS = 5000;
const CLAUDE_CHECK_TIMEOUT_MS = 180000;
const FOLDER_PICK_TIMEOUT_MS = 600000;

const TAB_KEYS = {
  general: ["folderPick"],
  schedule: [],
  episode: [],
  claude: ["claudeCheck", "claudeProfiles"],
  speech: ["preview", "pronunciations", "elevenVoices"],
  access: ["secrets"],
  limits: [],
  about: ["update"],
};

const ready = (data) => ({ status: "ready", data, error: null });
const loading = (previous) => ({ status: "loading", data: previous?.data ?? null, error: null });
const failed = (previous, error) => ({ status: "error", data: previous?.data ?? null, error });

export const settingsView = {
  keys(route) {
    const tab = settingsTab(route.params);
    const form = FORM_TABS.has(tab) ? ["settings", "settingsSave"] : [];
    return [...form, ...TAB_KEYS[tab], "settingsMessage"];
  },

  enter(ctx, route) {
    const state = ctx.store.get();
    const tab = settingsTab(route.params);
    if (state.settingsMessage) ctx.store.set({ settingsMessage: null });
    // Ein ungespeicherter Entwurf bleibt beim Wechsel der Reiter erhalten.
    if (!state.settings?.data || !isDirty(state.settings.data, state.settingsDraft)) loadSettings(ctx);
    if (tab === "access") loadSecrets(ctx);
    if (tab === "speech") {
      loadPronunciations(ctx);
      if (!state.elevenVoices?.data && state.elevenVoices?.status !== "loading") ctx.actions.loadElevenVoices?.();
    }
    if (tab === "claude" && !state.claudeProfiles) loadClaudeProfiles(ctx);
    if (tab === "about") ctx.actions.loadUpdate();
  },

  /** Beim Verlassen vergisst die Ansicht den letzten Reiter: der nächste Besuch beginnt ohne Bewegung. */
  leave() {
    lastTab = null;
    motion = null;
  },

  render(state, ctx) {
    const tab = settingsTab(state.route.params);
    if (lastTab !== null && lastTab !== tab) motion = { from: lastTab, to: tab, start: now() };
    lastTab = tab;
    const nav = subTabs(tab);
    const panel = el("div", { class: "settings__panel" },
      message(state.settingsMessage),
      FORM_TABS.has(tab) ? formTab(tab, state, ctx) : null,
      tab === "access" ? accessTab(state, ctx) : null,
      tab === "about" ? renderAbout(state, ctx) : null);
    // Nach dem Einhängen, vor dem nächsten Bild: Marke setzen und einen laufenden Reiterwechsel fortsetzen.
    queueMicrotask(() => placeInk(nav, panel, tab));
    return el("div", { class: "settings" }, nav, panel);
  },
};

// ---------- Reiter: gleitende Tintenmarke ----------
// Beim Reiterwechsel zeichnet die Ansicht mehrfach neu (Einstellungen laden nach). Die Bewegung hängt deshalb nicht an
// einem Knoten: Sie merkt sich Start und Zeitpunkt des Wechsels und setzt auf jeder neuen Reiterleiste an der Stelle
// fort, an der die alte aufgehört hat (Web Animations mit vorgestellter Zeit).

const INK_MS = 460;
const PANEL_MS = 420;
let lastTab = null;
let motion = null; // { from, to, start } des laufenden Reiterwechsels
let inked = null; // { nav, tab } der gezeigten Reiterleiste, für die Neuberechnung bei geänderter Fensterbreite

const now = () => globalThis.performance?.now?.() ?? Date.now();
const reducedMotion = () => globalThis.window?.matchMedia?.("(prefers-reduced-motion: reduce)")?.matches === true;

/** Lage eines Reiters in der Leiste als Stil der Marke; null, wenn es ihn nicht gibt. */
function inkFrame(nav, tab) {
  const link = [...nav.querySelectorAll(".subtab")].find((a) => a.dataset.tab === tab);
  return link ? { transform: `translate(${link.offsetLeft}px,${link.offsetTop}px)`, width: `${link.offsetWidth}px`, height: `${link.offsetHeight}px` } : null;
}

/**
 * Setzt die Marke auf den aktiven Reiter. Läuft gerade ein Wechsel, gleitet sie vom alten Reiter herüber und der Inhalt
 * fährt aus derselben Richtung ein – auch wenn die Leiste inzwischen neu gezeichnet wurde. Ohne Layout (Tests, nicht
 * eingehängt) bleibt der aktive Reiter schlicht gefüllt.
 */
function placeInk(nav, panel, tab) {
  if (!nav.isConnected) return;
  const ink = nav.querySelector(".subtabs__ink");
  const target = inkFrame(nav, tab);
  if (!ink || !target) return;
  Object.assign(ink.style, target);
  nav.classList.add("has-ink");
  inked = { nav, tab };

  const elapsed = motion && motion.to === tab ? now() - motion.start : Infinity;
  if (elapsed >= INK_MS || reducedMotion() || typeof ink.animate !== "function") {
    motion = null;
    return;
  }
  const origin = inkFrame(nav, motion.from);
  if (!origin) return;
  ink.animate([origin, target], { duration: INK_MS, easing: "cubic-bezier(.7,0,.15,1)" }).currentTime = elapsed;
  if (elapsed < PANEL_MS) {
    const order = SETTINGS_TABS.map((t) => t.id);
    const shift = order.indexOf(tab) > order.indexOf(motion.from) ? 36 : -36;
    panel.animate([{ opacity: 0, transform: `translateX(${shift}px)` }, { opacity: 1, transform: "none" }],
      { duration: PANEL_MS, easing: "cubic-bezier(.2,.7,.2,1)" }).currentTime = elapsed;
  }
}

globalThis.window?.addEventListener?.("resize", () => {
  if (!inked?.nav.isConnected) return;
  const frame = inkFrame(inked.nav, inked.tab);
  if (frame) Object.assign(inked.nav.querySelector(".subtabs__ink").style, frame);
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

/** Ändert den Entwurf ohne Neuzeichnen (settingsDraft gehört zu keinem Reiter-Schlüssel). */
function edit(ctx, path, value) {
  ctx.store.set((s) => ({ settingsDraft: setPath(draftOf(s), path, value) }));
}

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
  ctx.store.set({ settingsDraft: saved, settingsSave: null });
}

function say(ctx, kind, text) {
  ctx.store.set({ settingsMessage: text ? { kind, text } : null });
}

async function loadSecrets(ctx) {
  const { store, bridge } = ctx;
  store.set((s) => ({ secrets: loading(s.secrets) }));
  try {
    store.set({ secrets: ready(await bridge.request("secrets.status")) });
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
    replaceSecret(ctx, entry);
    say(ctx, "ok", `${label} ist hinterlegt.`);
  } catch (error) {
    say(ctx, "error", `${label} nicht hinterlegt: ${error.message}`);
  }
}

async function clearSecret(ctx, service, label) {
  if (!globalThis.confirm?.(`${label} wirklich entfernen?`)) return;
  try {
    replaceSecret(ctx, await ctx.bridge.request("secrets.clear", { service }));
    say(ctx, "ok", `${label} entfernt.`);
  } catch (error) {
    say(ctx, "error", `${label} nicht entfernt: ${error.message}`);
  }
}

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

// ---------- Bausteine ----------

function subTabs(active) {
  return el("nav", { class: "subtabs", "aria-label": "Einstellungen" },
    SETTINGS_TABS.map((tab) => el("a", {
      class: `subtab${tab.id === active ? " subtab--active" : ""}`,
      href: buildRoute("settings", tab.id),
      "data-tab": tab.id,
      "aria-current": tab.id === active ? "page" : null,
    }, tab.label)),
    el("i", { class: "subtabs__ink", "aria-hidden": "true" }));
}

function message(notice) {
  if (!notice) return null;
  return el("p", { class: `form-message form-message--${notice.kind}`, role: notice.kind === "error" ? "alert" : "status" },
    icon(notice.kind === "error" ? "error_outline" : "check_circle"), el("span", {}, notice.text));
}

const fieldId = (path) => `set-${path.replaceAll(".", "-")}`;

function field(label, control, hint, invalid) {
  return el("div", { class: `field${invalid ? " field--invalid" : ""}` },
    el("label", { class: "field__label", for: control.getAttribute?.("id") ?? null }, label),
    control,
    hint ? el("span", { class: "field__hint" }, hint) : null);
}

function textInput(ctx, draft, path, { type = "text", placeholder, list, invalid } = {}) {
  return el("input", {
    class: "input", type, id: fieldId(path), value: getPath(draft, path) ?? "", placeholder, list,
    autocomplete: "off", spellcheck: "false", "aria-invalid": invalid ? "true" : null,
    oninput: (event) => edit(ctx, path, event.target.value),
  });
}

function numberInput(ctx, draft, spec, invalid) {
  return el("input", {
    class: "input input--number", type: "number", id: fieldId(spec.path), value: getPath(draft, spec.path) ?? "",
    min: spec.min, max: spec.max, step: spec.step ?? "1", "aria-invalid": invalid ? "true" : null,
    oninput: (event) => edit(ctx, spec.path, parseNumber(event.target.value, { integer: spec.integer !== false })),
  });
}

function checkbox(ctx, draft, path, label, hint) {
  return el("label", { class: "check" },
    el("input", { type: "checkbox", id: fieldId(path), checked: Boolean(getPath(draft, path)), onchange: (event) => edit(ctx, path, event.target.checked) }),
    el("span", {}, el("span", { class: "check__label" }, label), hint ? el("span", { class: "field__hint" }, hint) : null));
}

function select(ctx, draft, path, options) {
  const current = getPath(draft, path);
  return el("select", { class: "input", id: fieldId(path), onchange: (event) => edit(ctx, path, event.target.value) },
    options.map((o) => el("option", { value: o.id, selected: o.id === current }, o.label)));
}

function numberFields(ctx, draft, tab, invalidPaths) {
  return NUMBER_FIELDS[tab].map((spec) => field(spec.label, numberInput(ctx, draft, spec, invalidPaths.has(spec.path)), spec.hint, invalidPaths.has(spec.path)));
}

// ---------- Formular-Reiter ----------

function formTab(tab, state, ctx) {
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
  const body = {
    general: generalFields, schedule: scheduleFields, episode: episodeFields, claude: claudeFields, speech: speechFields, limits: limitFields,
  }[tab](ctx, draft, invalidPaths, state);

  const form = el("form", {
    class: "settings-form", novalidate: true,
    onsubmit: (event) => { event.preventDefault(); saveSettings(ctx); },
  },
  el("section", { class: "section form-section" }, body),
  saveBar(save, ctx));

  return el("div", { class: "settings__body" }, form, tab === "speech" ? [previewSection(state, ctx), pronunciationSection(state, ctx)] : null);
}

function saveBar(save, ctx) {
  const saving = save?.status === "saving";
  return el("div", { class: "form-actions" },
    el("button", { class: "button", type: "submit", disabled: saving }, icon("save"), saving ? "Speichert …" : "Speichern"),
    el("button", { class: "button button--secondary", type: "button", disabled: saving, onclick: () => discardDraft(ctx) }, "Änderungen verwerfen"),
    save?.status === "saved" ? el("span", { class: "form-actions__ok", role: "status" }, icon("check_circle"), "Gespeichert") : null,
    save?.status === "error" ? errorList(save.errors) : null);
}

function errorList(errors) {
  return el("div", { class: "form-errors", role: "alert" },
    el("p", {}, "Nicht gespeichert – bitte prüfen:"),
    el("ul", {}, errors.map((e) => el("li", {},
      e.message,
      e.path ? [" ", el("a", { href: buildRoute("settings", tabOfPath(e.path)) }, `(${SETTINGS_TABS.find((t) => t.id === tabOfPath(e.path))?.label})`)] : null))));
}

function generalFields(ctx, draft, invalidPaths, state) {
  const pick = state.folderPick;
  return [
    el("h2", {}, "Allgemein"),
    checkbox(ctx, draft, "enabled", "Mitschnitt aktiv", "Hauptschalter: aus heißt keine Läufe nach Zeitplan; Archiv und Player bleiben nutzbar."),
    checkbox(ctx, draft, "autostart", systemTexts(platformOf(state.version)).autostart, "Startet Mitschnitt beim Anmelden im Hintergrund."),
    field("Ausgabeordner",
      el("div", { class: "field__row" },
        textInput(ctx, draft, "outputFolder", { placeholder: "leer = keine Kopie", invalid: invalidPaths.has("outputFolder") }),
        el("button", { class: "button button--secondary", type: "button", disabled: pick?.status === "loading", onclick: () => pickOutputFolder(ctx) },
          icon("folder_open"), pick?.status === "loading" ? "Wählen …" : "Ordner wählen")),
      pick?.status === "error" ? `Ordnerauswahl nicht möglich: ${pick.error.message} Den Pfad kannst du auch eintippen.`
        : "Jede fertige Folge wird als MP3 zusätzlich hierhin kopiert. Der Ordner muss existieren.",
      invalidPaths.has("outputFolder")),
  ];
}

function scheduleFields(ctx, draft, invalidPaths) {
  const days = getPath(draft, "schedule.days") ?? [];
  return [
    el("h2", {}, "Zeitplan"),
    el("fieldset", { class: `field days${invalidPaths.has("schedule.days") ? " field--invalid" : ""}` },
      el("legend", { class: "field__label" }, "Wochentage"),
      el("div", { class: "days__list" }, DAYS.map((day) => el("label", { class: "day" },
        el("input", {
          type: "checkbox", value: day.id, checked: days.includes(day.id),
          onchange: (event) => ctx.store.set((s) => {
            const current = draftOf(s);
            return { settingsDraft: setPath(current, "schedule.days", toggleDay(getPath(current, "schedule.days"), day.id, event.target.checked)) };
          }),
        }),
        el("span", {}, day.label))))),
    field("Folge fertig um", textInput(ctx, draft, "schedule.time", { type: "time", invalid: invalidPaths.has("schedule.time") }),
      "Uhrzeit, zu der die Folge bereitliegen soll.", invalidPaths.has("schedule.time")),
    ...numberFields(ctx, draft, "schedule", invalidPaths),
  ];
}

function episodeFields(ctx, draft, invalidPaths) {
  return [
    el("h2", {}, "Folge"),
    field("Sprechweise", select(ctx, draft, "speech.style", SPEECH_STYLES), "Wie lebendig die Stimmen sprechen (ElevenLabs)."),
    el("div", { class: "field-grid" }, numberFields(ctx, draft, "episode", invalidPaths)),
  ];
}

function claudeFields(ctx, draft, invalidPaths, state) {
  const profiles = profileNames(state.claudeProfiles?.data);
  const check = state.claudeCheck;
  let checkLine = null;
  if (check?.status === "loading") checkLine = el("p", { class: "check-result", role: "status" }, icon("hourglass_empty"), "Prüfe Claude … (bis zu zwei Minuten)");
  else if (check?.status === "error") checkLine = el("p", { class: "check-result check-result--error", role: "alert" }, icon("error_outline"), `Prüfung nicht möglich: ${check.error.message}`);
  else if (check?.status === "ready") {
    const result = claudeCheckText(check.data);
    checkLine = el("p", { class: `check-result check-result--${result.ok ? "ok" : "error"}`, role: result.ok ? "status" : "alert" },
      icon(result.ok ? "check_circle" : "error_outline"), result.text);
  }

  return [
    el("h2", {}, "Claude"),
    el("p", { class: "muted" }, "Mitschnitt ruft ausschließlich den lokalen claude-Prozess mit dem gewählten Konto auf – kein API-Schlüssel."),
    field("Konto", textInput(ctx, draft, "claude.profile", { list: "claude-profiles", placeholder: "standard" }),
      "„standard“ oder Name eines MCACC-Profils unter ~/.mcacc/profiles."),
    el("datalist", { id: "claude-profiles" }, profiles.map((name) => el("option", { value: name }))),
    field("Pfad zu claude", textInput(ctx, draft, "claude.executablePath", { placeholder: "leer = Suche im PATH" })),
    el("div", { class: "field__row" },
      el("button", { class: "button button--secondary", type: "button", disabled: check?.status === "loading", onclick: () => checkClaude(ctx) }, icon("verified"), "Prüfen"),
      checkLine),
    el("h3", {}, "Modelle je Schritt"),
    el("datalist", { id: "claude-models" }, MODEL_SUGGESTIONS.map((name) => el("option", { value: name }))),
    el("div", { class: "field-grid" }, MODEL_STEPS.map((step) => {
      const path = `models.${step.id}`;
      return field(step.label, textInput(ctx, draft, path, { list: "claude-models", invalid: invalidPaths.has(path) }), null, invalidPaths.has(path));
    })),
  ];
}

function profileNames(data) {
  const items = Array.isArray(data) ? data : data?.items ?? data?.profiles ?? [];
  return items.map((item) => (typeof item === "string" ? item : item?.key ?? item?.name)).filter((name) => typeof name === "string" && name.length > 0);
}

/** Auswahl einer ElevenLabs-Stimme aus dem Konto; darunter bleibt die Voice-ID direkt eintragbar. */
function voiceField(ctx, draft, path, label, voices, invalid) {
  const current = getPath(draft, path) ?? "";
  const options = voiceOptions(voices, current);
  const idInput = textInput(ctx, draft, path, { invalid, placeholder: "Voice-ID" });
  if (options.length === 0 || !voices) return field(label, idInput, "Voice-ID aus ElevenLabs.", invalid);
  const picker = el("select", {
    class: "input", "aria-label": `${label} auswählen`, "data-voice-select": path,
    onchange: (event) => edit(ctx, path, event.target.value),
  }, options.map((option) => el("option", { value: option.id, selected: option.id === current }, option.label)));
  return el("div", { class: `field${invalid ? " field--invalid" : ""}` },
    el("label", { class: "field__label", for: fieldId(path) }, label),
    picker,
    idInput,
    el("span", { class: "field__hint" }, "Stimme aus deinem ElevenLabs-Konto wählen oder eine Voice-ID eintragen."));
}

function voiceListLine(ctx, voices) {
  const reload = el("button", { class: "button button--secondary", type: "button", disabled: voices?.status === "loading", "data-action": "voices-reload",
    onclick: () => ctx.actions.loadElevenVoices?.() }, icon("refresh"), "Stimmen neu laden");
  let text = null;
  if (voices?.status === "loading") text = el("p", { class: "check-result", role: "status" }, icon("hourglass_empty"), "Lade Stimmen aus ElevenLabs …");
  else if (voices?.status === "error") text = el("p", { class: "check-result check-result--error", role: "alert" }, icon("error_outline"), `Stimmenliste nicht verfügbar: ${voices.error.message}`);
  else if (voices?.data) {
    const count = voices.data.items?.length ?? 0;
    text = el("p", { class: "check-result check-result--ok", role: "status" }, icon("check_circle"), `${count} ${count === 1 ? "Stimme" : "Stimmen"} im ElevenLabs-Konto.`);
  }
  return el("div", { class: "field__row" }, reload, text);
}

function speechFields(ctx, draft, invalidPaths, state) {
  const voices = state?.elevenVoices;
  const texts = systemTexts(platformOf(state?.version));
  return [
    el("h2", {}, "Stimmen"),
    el("fieldset", { class: "field" },
      el("legend", { class: "field__label" }, "Dienst"),
      el("div", { class: "radios" }, SPEECH_PROVIDERS.map((provider) => el("label", { class: "check" },
        el("input", {
          type: "radio", name: "speech-provider", value: provider.id, checked: getPath(draft, "speech.provider") === provider.id,
          onchange: (event) => event.target.checked && edit(ctx, "speech.provider", provider.id),
        }),
        el("span", {}, provider.id === "windows" ? texts.fallbackProvider : provider.label))))),
    el("p", { class: "muted" }, texts.fallbackNote),
    el("div", { class: "field-grid" },
      voiceField(ctx, draft, "speech.voiceA", "ElevenLabs-Stimme A (erklärt)", voices?.data, invalidPaths.has("speech.voiceA")),
      voiceField(ctx, draft, "speech.voiceB", "ElevenLabs-Stimme B (hinterfragt)", voices?.data, invalidPaths.has("speech.voiceB")),
      texts.hasSystemVoice ? field("Windows-Stimme A", textInput(ctx, draft, "speech.windowsVoiceA", { placeholder: "leer = erste deutsche Stimme" })) : null,
      texts.hasSystemVoice ? field("Windows-Stimme B", textInput(ctx, draft, "speech.windowsVoiceB", { placeholder: "leer = zweite deutsche Stimme" })) : null),
    voiceListLine(ctx, voices),
  ];
}

function limitFields(ctx, draft, invalidPaths) {
  return [
    el("h2", {}, "Limits"),
    el("p", { class: "muted" }, "Grenzen je Kalendermonat; ab der Warnschwelle meldet sich Mitschnitt, am Limit wird nichts mehr verbraucht."),
    el("div", { class: "field-grid" }, numberFields(ctx, draft, "limits", invalidPaths)),
  ];
}

// ---------- Stimmen: Probe und Aussprache ----------

function previewSection(state, ctx) {
  const preview = state.preview;
  const audioUrl = preview?.status === "ready" ? safeMediaUrl(preview.data?.audioUrl) : null;
  return el("section", { class: "section" },
    el("h3", {}, icon("record_voice_over"), "Hörprobe"),
    el("p", { class: "muted" }, "Spricht den Text mit Stimme A und B – mit den Stimmen oben, auch ungespeichert, und der Aussprache-Liste. Bei ElevenLabs kostet das Credits."),
    el("form", { class: "field__row", onsubmit: (event) => { event.preventDefault(); previewSpeech(ctx); } },
      el("input", {
        class: "input", type: "text", maxlength: 200, "aria-label": "Text der Hörprobe", value: state.previewText ?? DEFAULT_PREVIEW_TEXT,
        oninput: (event) => ctx.store.set({ previewText: event.target.value }),
      }),
      el("button", { class: "button", type: "submit", disabled: preview?.status === "loading" },
        icon("play_arrow"), preview?.status === "loading" ? "Erzeuge Probe …" : "Probe anhören")),
    preview?.status === "error" ? el("p", { class: "check-result check-result--error", role: "alert" }, icon("error_outline"), preview.error.message) : null,
    audioUrl ? el("audio", { class: "preview-audio", controls: true, autoplay: true, src: audioUrl }) : null,
    audioUrl && preview.data.credits > 0 ? el("span", { class: "muted" }, `${preview.data.credits} ElevenLabs-Credits verbraucht`) : null);
}

function pronunciationSection(state, ctx) {
  const loadable = state.pronunciations;
  const items = loadable?.data?.items;
  let content;
  if (!items) {
    content = loadable?.status === "error"
      ? errorState(`Aussprache-Liste nicht verfügbar: ${loadable.error.message}`, { label: "Erneut versuchen", run: () => loadPronunciations(ctx) })
      : loadingState("Lade Aussprache-Liste …");
  } else {
    content = el("table", { class: "table pronunciations" },
      el("thead", {}, el("tr", {}, el("th", {}, "Begriff"), el("th", {}, "Gesprochen als"), el("th", {}, "Aktiv"), el("th", {}, ""))),
      el("tbody", {}, items.map((item) => pronunciationRow(item, ctx)), addPronunciationRow(ctx)));
  }
  return el("section", { class: "section" },
    el("h3", {}, icon("spellcheck"), "Aussprache"),
    el("p", { class: "muted" }, "Begriffe, die die Stimmen anders sprechen sollen; gilt nur für die Vertonung, Skript und Anzeige bleiben unverändert."),
    items?.length === 0 ? emptyState("Noch keine Einträge – unten hinzufügen.") : null,
    content);
}

function pronunciationRow(item, ctx) {
  const term = el("input", { class: "input", type: "text", value: item.term, maxlength: 100, "aria-label": `Begriff ${item.term}` });
  const spoken = el("input", { class: "input", type: "text", value: item.spoken, maxlength: 100, "aria-label": `Sprechform von ${item.term}` });
  const update = (enabled) => changePronunciation(ctx, "pronunciations.update",
    { id: item.id, term: term.value, spoken: spoken.value, enabled }, `Aussprache „${term.value}“ gespeichert.`);
  return el("tr", {},
    el("td", {}, term),
    el("td", {}, spoken),
    el("td", {}, el("input", { type: "checkbox", checked: item.enabled, "aria-label": `${item.term} aktiv`, onchange: (event) => update(event.target.checked) })),
    el("td", { class: "table__actions" },
      el("button", { class: "button button--secondary", type: "button", onclick: () => update(item.enabled) }, "Speichern"),
      el("button", {
        class: "button button--danger", type: "button", "aria-label": `${item.term} löschen`,
        onclick: () => globalThis.confirm?.(`Aussprache „${item.term}“ löschen?`)
          && changePronunciation(ctx, "pronunciations.delete", { id: item.id }, `Aussprache „${item.term}“ gelöscht.`),
      }, icon("delete"))));
}

function addPronunciationRow(ctx) {
  const term = el("input", { class: "input", type: "text", maxlength: 100, placeholder: "z. B. Claude", "aria-label": "Neuer Begriff" });
  const spoken = el("input", { class: "input", type: "text", maxlength: 100, placeholder: "z. B. Klohd", "aria-label": "Neue Sprechform" });
  return el("tr", { class: "pronunciations__add" },
    el("td", {}, term),
    el("td", {}, spoken),
    el("td", {}, ""),
    el("td", { class: "table__actions" },
      el("button", {
        class: "button", type: "button",
        onclick: () => changePronunciation(ctx, "pronunciations.add", { term: term.value, spoken: spoken.value }, `Aussprache „${String(term.value ?? "").trim()}“ hinzugefügt.`),
      }, icon("add"), "Hinzufügen")));
}

// ---------- Zugänge ----------

function accessTab(state, ctx) {
  const loadable = state.secrets;
  const items = loadable?.data?.items;
  if (!items) {
    if (loadable?.status === "error") {
      return errorState(`Zugänge nicht verfügbar: ${loadable.error.message}`, { label: "Erneut versuchen", run: () => loadSecrets(ctx) });
    }
    return loadingState("Lade Zugänge …");
  }
  return el("section", { class: "section" },
    el("h2", {}, "Zugänge"),
    el("p", { class: "muted" }, "Schlüssel werden verschlüsselt gespeichert und nie wieder angezeigt – hier steht nur, ob einer hinterlegt ist."),
    el("div", { class: "secrets" }, items.map((entry) => secretRow(entry, ctx))));
}

function secretRow(entry, ctx) {
  const input = el("input", {
    class: "input", type: "password", id: `secret-${entry.service}`, autocomplete: "off", spellcheck: "false",
    placeholder: entry.isSet ? "Neuen Wert eingeben, um ihn zu ersetzen" : "Wert eingeben",
  });
  return el("form", { class: "secret", onsubmit: (event) => { event.preventDefault(); setSecret(ctx, entry.service, entry.label, input); } },
    el("div", { class: "secret__head" },
      el("label", { class: "field__label", for: `secret-${entry.service}` }, entry.label),
      badge(secretStatusLabel(entry))),
    entry.hint ? el("span", { class: "field__hint" }, entry.hint) : null,
    el("div", { class: "field__row" },
      input,
      el("button", { class: "button", type: "submit" }, icon("key"), entry.isSet ? "Ersetzen" : "Hinterlegen"),
      entry.isSet ? el("button", { class: "button button--danger", type: "button", onclick: () => clearSecret(ctx, entry.service, entry.label) }, "Entfernen") : null));
}

