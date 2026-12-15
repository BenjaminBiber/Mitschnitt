// Einstellungen ohne DOM: Reiter, Felder mit Grenzen (contracts/settings.schema.json), Entwurf lesen/ändern, Vorprüfung.
// Maßgeblich bleibt die Prüfung im Host (SettingsValidator); die Vorprüfung hier spart nur den Weg dorthin.

export const SETTINGS_TABS = [
  { id: "general", label: "Allgemein", icon: "tune" },
  { id: "schedule", label: "Zeitplan", icon: "event" },
  { id: "overview", label: "Überblick", icon: "newspaper" },
  { id: "episode", label: "Folge", icon: "graphic_eq" },
  { id: "claude", label: "Claude", icon: "smart_toy" },
  { id: "speech", label: "Stimmen", icon: "record_voice_over" },
  { id: "access", label: "Zugänge", icon: "key" },
  { id: "telegram", label: "Telegram", icon: "send" },
  { id: "limits", label: "Limits", icon: "speed" },
  { id: "about", label: "Über & Updates", icon: "info" },
];

export const DEFAULT_SETTINGS_TAB = "general";

/** Reiter aus den Routen-Parametern; Unbekanntes wird zu „Allgemein“. */
export function settingsTab(params) {
  const id = params?.[0];
  return SETTINGS_TABS.some((t) => t.id === id) ? id : DEFAULT_SETTINGS_TAB;
}

export const DAYS = [
  { id: "Monday", label: "Mo" },
  { id: "Tuesday", label: "Di" },
  { id: "Wednesday", label: "Mi" },
  { id: "Thursday", label: "Do" },
  { id: "Friday", label: "Fr" },
  { id: "Saturday", label: "Sa" },
  { id: "Sunday", label: "So" },
];

export const MODEL_STEPS = [
  { id: "prefilter", label: "Vorfilter", hint: "Sortiert grob aus – viele kleine Aufrufe." },
  { id: "webSearch", label: "Websuche", hint: "Liest die Originalquellen nach." },
  { id: "analyze", label: "Analyse", hint: "Bewertet und fasst zusammen." },
  { id: "suggest", label: "Einsatzvorschläge", hint: "Verbindet Neuigkeiten mit deinen Projekten." },
  { id: "brief", label: "Projekt-Steckbriefe", hint: "Liest Projektordner als Schnappschuss." },
  { id: "script", label: "Skript", hint: "Schreibt den Dialog der Folge." },
];

export const MODEL_SUGGESTIONS = ["haiku", "sonnet", "opus"];

export const SPEECH_STYLES = [
  { id: "lively", label: "Lebhaft" },
  { id: "natural", label: "Natürlich" },
  { id: "neutral", label: "Neutral" },
];

export const SPEECH_PROVIDERS = [
  { id: "elevenlabs", label: "ElevenLabs" },
  { id: "windows", label: "Windows-Stimme" },
];

/** Kassettenansicht (cassette3d): 3D-Modell oder flache Kassetten. */
export const CASSETTE_VIEWS = [
  { id: "3d", label: "3D", icon: "view_in_ar" },
  { id: "2d", label: "2D", icon: "crop_16_9" },
];

/** Kassettenansicht in Worten; fehlt cassette3d in alten Einstellungen, gilt 3D. */
export function cassetteViewText(settings) {
  if (settings?.cassette3d === false) return "2D";
  return settings?.materialMode === true ? "3D · Material" : "3D · Zeichnung";
}

/** Zahlenfelder je Reiter mit Grenzen aus dem Schema; integer:false erlaubt Nachkommastellen. */
export const NUMBER_FIELDS = {
  schedule: [
    { path: "schedule.leadMinutes", label: "Vorlauf in Minuten", min: 0, max: 240, hint: "So viel früher beginnt der Lauf, damit die Folge zur Uhrzeit fertig ist." },
  ],
  overview: [
    { path: "overview.maxItems", label: "Meldungen je Kanal", min: 1, max: 50 },
    { path: "overview.maxClassificationsPerDay", label: "Einordnungen je Tag", min: 0, max: 5000 },
  ],
  episode: [
    { path: "maxTopics", label: "Themen je Folge", min: 1, max: 10 },
    { path: "maxBriefs", label: "Kurzmeldungen je Kanal", min: 0, max: 10 },
    { path: "showcaseSlots", label: "Plätze für Projekt-Vorstellungen", min: 0, max: 10, hint: "Höchstens so viele wie Themen." },
    { path: "minScore", label: "Mindestpunktzahl", min: 0, max: 100 },
    { path: "freshnessDays", label: "Höchstalter in Tagen", min: 1, max: 30 },
    { path: "maxDialogueSeconds", label: "Dialog höchstens (Sekunden)", min: 60, max: 1200 },
    { path: "maxClosingSeconds", label: "Schlussblock höchstens (Sekunden)", min: 0, max: 180 },
    { path: "maxEpisodeChars", label: "Zeichen je Folge höchstens", min: 500, max: 20000 },
  ],
  limits: [
    { path: "limits.elevenLabsCreditsPerMonth", label: "ElevenLabs-Credits je Monat", min: 0 },
    { path: "limits.xUsdPerMonth", label: "X-Budget je Monat (USD)", min: 0, integer: false, step: "0.01" },
    { path: "limits.warnAtPercent", label: "Warnen ab (Prozent)", min: 1, max: 100 },
    { path: "xApi.maxPostsPerSource", label: "X-Posts je Quelle", min: 5, max: 100 },
    { path: "xApi.maxPostsPerRun", label: "X-Posts je Lauf", min: 5, max: 1000 },
  ],
};

const TIME_PATTERN = /^([01][0-9]|2[0-3]):[0-5][0-9]$/;

/** Wert unter "a.b.c"; fehlende Zwischenstufen ergeben undefined. */
export function getPath(object, path) {
  return path.split(".").reduce((value, key) => (value === null || value === undefined ? undefined : value[key]), object);
}

/** Kopie von object mit value unter "a.b.c"; das Original bleibt unverändert. */
export function setPath(object, path, value) {
  const [key, ...rest] = path.split(".");
  const current = object ?? {};
  return { ...current, [key]: rest.length === 0 ? value : setPath(current[key], rest.join("."), value) };
}

/** Eingabe eines Zahlenfelds: leere oder ungültige Eingaben bleiben als Text stehen und fallen in der Vorprüfung auf. */
export function parseNumber(raw, { integer = true } = {}) {
  const text = String(raw ?? "").trim().replace(",", ".");
  if (text === "") return text;
  const value = Number(text);
  if (!Number.isFinite(value) || (integer && !Number.isInteger(value))) return String(raw);
  return value;
}

/** Wochentag an- oder abwählen; die Reihenfolge folgt der Woche. */
export function toggleDay(days, day, checked) {
  const set = new Set(days ?? []);
  if (checked) set.add(day);
  else set.delete(day);
  return DAYS.map((d) => d.id).filter((id) => set.has(id));
}

/** Vorprüfung wie SettingsValidator; liefert [{path, message}], leer heißt unauffällig. */
export function validateSettings(settings) {
  const errors = [];
  const add = (path, message) => errors.push({ path, message });

  const days = getPath(settings, "schedule.days") ?? [];
  if (days.length === 0) add("schedule.days", "Mindestens ein Wochentag muss gewählt sein.");
  if (!TIME_PATTERN.test(String(getPath(settings, "schedule.time") ?? "").trim())) {
    add("schedule.time", "Die Uhrzeit muss im Format HH:mm angegeben sein.");
  }

  const overviewDays = getPath(settings, "overview.days") ?? [];
  if (overviewDays.length === 0) add("overview.days", "Für den Überblick muss mindestens ein Wochentag gewählt sein.");
  if (!TIME_PATTERN.test(String(getPath(settings, "overview.time") ?? "").trim())) {
    add("overview.time", "Die Uhrzeit des Überblicks muss im Format HH:mm angegeben sein.");
  }

  for (const field of Object.values(NUMBER_FIELDS).flat()) {
    const value = getPath(settings, field.path);
    const integer = field.integer !== false;
    if (typeof value !== "number" || !Number.isFinite(value) || (integer && !Number.isInteger(value))) {
      add(field.path, `${field.label}: bitte eine ${integer ? "ganze " : ""}Zahl eingeben.`);
    } else if (value < field.min || (field.max !== undefined && value > field.max)) {
      add(field.path, field.max === undefined
        ? `${field.label}: mindestens ${field.min}.`
        : `${field.label}: zwischen ${field.min} und ${field.max}.`);
    }
  }

  const topics = getPath(settings, "maxTopics");
  const slots = getPath(settings, "showcaseSlots");
  if (typeof topics === "number" && typeof slots === "number" && slots > topics) {
    add("showcaseSlots", "Die Zahl der Projekt-Plätze darf die Zahl der Themen nicht übersteigen.");
  }

  for (const step of MODEL_STEPS) {
    if (!String(getPath(settings, `models.${step.id}`) ?? "").trim()) add(`models.${step.id}`, `Modell für ${step.label} fehlt.`);
  }

  if (getPath(settings, "telegram.enabled") === true && getPath(settings, "telegram.sendAudio") === false
    && getPath(settings, "telegram.sendReport") === false) {
    add("telegram.sendAudio", "Für Telegram muss Audio oder Bericht gewählt sein.");
  }

  if (getPath(settings, "speech.provider") === "elevenlabs") {
    for (const voice of ["voiceA", "voiceB"]) {
      if (!String(getPath(settings, `speech.${voice}`) ?? "").trim()) {
        add(`speech.${voice}`, "Für ElevenLabs müssen beide Stimmen angegeben sein.");
      }
    }
  }
  return errors;
}

/** Reiter, in dem ein Feld liegt – damit Fehlermeldungen auf den richtigen Reiter verweisen. */
export function tabOfPath(path) {
  if (path.startsWith("schedule.")) return "schedule";
  if (path.startsWith("overview.")) return "overview";
  if (path.startsWith("models.") || path.startsWith("claude.")) return "claude";
  if (path.startsWith("speech.")) return "speech";
  if (path.startsWith("limits.") || path.startsWith("xApi.")) return "limits";
  if (path === "enabled" || path === "autostart" || path === "outputFolder" || path === "cassette3d" || path === "materialMode") return "general";
  if (path.startsWith("telegram.")) return "telegram";
  return "episode";
}

/** Meldungen des Hosts (VALIDATION, eine je Zeile) als Liste. */
export function serverErrors(message) {
  return String(message ?? "").split("\n").map((line) => line.trim()).filter((line) => line.length > 0);
}

/**
 * Geänderte Einstellungen als Pfade ("schedule.time", "models.script"); Listen zählen als ein Wert.
 * Fehlt eine Seite, gilt nichts als geändert.
 */
export function changedPaths(saved, draft, prefix = "") {
  if (!saved || !draft) return [];
  const keys = new Set([...Object.keys(saved), ...Object.keys(draft)]);
  const out = [];
  for (const key of keys) {
    const a = saved[key], b = draft[key];
    const path = prefix ? `${prefix}.${key}` : key;
    const nested = (v) => v !== null && typeof v === "object" && !Array.isArray(v);
    if (nested(a) && nested(b)) out.push(...changedPaths(a, b, path));
    else if (JSON.stringify(a ?? null) !== JSON.stringify(b ?? null)) out.push(path);
  }
  return out;
}

/** Sekunden als „6:00 min“. */
export function minutesText(seconds) {
  const value = Math.max(0, Math.round(Number(seconds) || 0));
  return `${Math.floor(value / 60)}:${String(value % 60).padStart(2, "0")} min`;
}

/** Startzeit des Laufs: Uhrzeit der fertigen Folge minus Vorlauf, über Mitternacht hinweg; null bei ungültiger Uhrzeit. */
export function startTime(schedule) {
  const time = String(schedule?.time ?? "");
  if (!TIME_PATTERN.test(time)) return null;
  const [h, m] = time.split(":").map(Number);
  const lead = Number(schedule?.leadMinutes) || 0;
  const t = (((h * 60 + m - lead) % 1440) + 1440) % 1440;
  return `${String(Math.floor(t / 60)).padStart(2, "0")}:${String(t % 60).padStart(2, "0")}`;
}

/** Die nächsten Folgen nach dem Zeitplan ab now: [{ day, date, time }]; day ist das Kürzel (Mo …). */
export function nextRuns(schedule, now = new Date(), count = 3) {
  const days = schedule?.days ?? [];
  const time = String(schedule?.time ?? "");
  if (days.length === 0 || !TIME_PATTERN.test(time)) return [];
  const [h, m] = time.split(":").map(Number);
  const out = [];
  for (let i = 0; out.length < count && i < 15; i++) {
    const date = new Date(now.getFullYear(), now.getMonth(), now.getDate() + i, h, m);
    if (date <= now) continue;
    const day = DAYS[(date.getDay() + 6) % 7];
    if (days.includes(day.id)) out.push({ day: day.label, date: `${date.getDate()}.${date.getMonth() + 1}.`, time });
  }
  return out;
}

const STYLE_LABELS = Object.fromEntries(SPEECH_STYLES.map((s) => [s.id, s.label]));

/**
 * Kurzfassung eines Reiters für die Navigation, aus Entwurf und geladenen Zuständen.
 * info: { secrets: [{isSet}], version, claudeOk, providerLabel }
 */
export function tabSummary(tab, draft, info = {}) {
  if (tab === "access") {
    const items = info.secrets ?? null;
    return items ? `${items.filter((i) => i.isSet).length} von ${items.length} hinterlegt` : "Schlüssel der Dienste";
  }
  if (tab === "about") return info.version ? `Version ${info.version}` : "Version und Updates";
  if (!draft) return "";
  switch (tab) {
    case "general": return `${draft.enabled ? "Aktiv" : "Aus"} · ${draft.autostart ? "Autostart" : "kein Autostart"}`;
    case "schedule": {
      const days = DAYS.filter((d) => (draft.schedule?.days ?? []).includes(d.id)).map((d) => d.label).join(", ");
      return `${days || "kein Tag"} · ${draft.schedule?.time ?? ""}`;
    }
    case "overview": {
      if (draft.overview?.enabled === false) return "Aus";
      const days = draft.overview?.days ?? [];
      return `${days.length === 7 ? "täglich" : DAYS.filter((d) => days.includes(d.id)).map((d) => d.label).join(", ") || "kein Tag"} · ${draft.overview?.time ?? ""}`;
    }
    case "episode": return `${draft.maxTopics} Themen · ≤ ${minutesText((Number(draft.maxDialogueSeconds) || 0) + (Number(draft.maxClosingSeconds) || 0))}`;
    case "claude": return `${draft.claude?.profile || "standard"}${info.claudeOk === true ? " · geprüft" : ""}`;
    case "speech": return `${info.providerLabel ?? draft.speech?.provider ?? ""} · ${STYLE_LABELS[draft.speech?.style] ?? draft.speech?.style ?? ""}`;
    case "limits": return `Warnung ab ${draft.limits?.warnAtPercent ?? "–"} %`;
    case "telegram": {
      const plan = telegramPlan(draft.telegram);
      return plan.connected ? `${plan.automatic ? "An" : "Aus"} · ${plan.chat}` : "Nicht verbunden";
    }
    default: return "";
  }
}

/**
 * Was über Telegram ankommt, aus settings.telegram (fehlende Schalter wie im Host: Audio und Bericht an).
 * { connected, chat, automatic, mode, content }
 */
export function telegramPlan(telegram) {
  const t = telegram ?? {};
  const connected = t.chatId !== null && t.chatId !== undefined;
  const audio = t.sendAudio !== false;
  const report = t.sendReport !== false;
  const automatic = connected && t.enabled === true;
  return {
    connected,
    chat: connected ? (String(t.chatName ?? "").trim() || "verbunden") : "nicht verbunden",
    automatic,
    mode: !connected ? "–" : automatic ? "nach jedem Lauf" : "nur auf Wunsch aus der Folge",
    content: audio && report ? "Audio und Bericht" : audio ? "Audio (ohne Audio der Bericht)" : "Bericht zum Lesen",
  };
}

/** Ob der Entwurf vom gespeicherten Stand abweicht. */
export function isDirty(saved, draft) {
  return JSON.stringify(saved ?? null) !== JSON.stringify(draft ?? null);
}

/** Anzeige eines Schlüssels: nur hinterlegt ja/nein, nie ein Wert. */
export function secretStatusLabel(entry) {
  return entry?.isSet ? { label: "hinterlegt", kind: "accent" } : { label: "nicht hinterlegt", kind: "muted" };
}

/** Ergebnis von claude.check ({ok?} oder Vorprüfung {version, kind, message}) als Zeile { ok, text }. */
export function claudeCheckText(result) {
  if (!result) return { ok: false, text: "Keine Antwort." };
  const kind = String(result.kind ?? "");
  const ok = typeof result.ok === "boolean" ? result.ok : kind.toUpperCase() === "OK" || result.kind === 0;
  const version = result.version ? `claude ${result.version}` : "claude";
  return ok ? { ok, text: `${version} ist bereit.` } : { ok, text: result.message || `${version}: Prüfung fehlgeschlagen (${kind || "unbekannt"}).` };
}

/**
 * Auswahl für eine ElevenLabs-Stimme: [{ id, label }] aus den Stimmen des Kontos, nach Name. Steht in den Einstellungen
 * eine ID, die das Konto nicht (mehr) führt, bleibt sie als erster Eintrag „Eigene Voice-ID …“ wählbar.
 */
export function voiceOptions(voices, currentId) {
  const items = Array.isArray(voices?.items) ? voices.items : [];
  const options = items.map((voice) => ({ id: voice.id, label: voice.details ? `${voice.name} – ${voice.details}` : voice.name }));
  const current = String(currentId ?? "").trim();
  if (current !== "" && !options.some((option) => option.id === current)) {
    options.unshift({ id: current, label: `Eigene Voice-ID (${current})` });
  }
  return options;
}
