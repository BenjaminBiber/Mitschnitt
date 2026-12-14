// Einstellungen ohne DOM: Reiter, Felder mit Grenzen (contracts/settings.schema.json), Entwurf lesen/ändern, Vorprüfung.
// Maßgeblich bleibt die Prüfung im Host (SettingsValidator); die Vorprüfung hier spart nur den Weg dorthin.

export const SETTINGS_TABS = [
  { id: "general", label: "Allgemein" },
  { id: "schedule", label: "Zeitplan" },
  { id: "episode", label: "Folge" },
  { id: "claude", label: "Claude" },
  { id: "speech", label: "Stimmen" },
  { id: "access", label: "Zugänge" },
  { id: "limits", label: "Limits" },
  { id: "about", label: "Über/Updates" },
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
  { id: "prefilter", label: "Vorfilter" },
  { id: "webSearch", label: "Websuche" },
  { id: "analyze", label: "Analyse" },
  { id: "suggest", label: "Einsatzvorschläge" },
  { id: "brief", label: "Projekt-Steckbriefe" },
  { id: "script", label: "Skript" },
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

/** Zahlenfelder je Reiter mit Grenzen aus dem Schema; integer:false erlaubt Nachkommastellen. */
export const NUMBER_FIELDS = {
  schedule: [
    { path: "schedule.leadMinutes", label: "Vorlauf in Minuten", min: 0, max: 240, hint: "So viel früher beginnt der Lauf, damit die Folge zur Uhrzeit fertig ist." },
  ],
  episode: [
    { path: "maxTopics", label: "Themen je Folge", min: 1, max: 10 },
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
  if (path.startsWith("models.") || path.startsWith("claude.")) return "claude";
  if (path === "speech.style") return "episode";
  if (path.startsWith("speech.")) return "speech";
  if (path.startsWith("limits.") || path.startsWith("xApi.")) return "limits";
  if (path === "enabled" || path === "autostart" || path === "outputFolder") return "general";
  return "episode";
}

/** Meldungen des Hosts (VALIDATION, eine je Zeile) als Liste. */
export function serverErrors(message) {
  return String(message ?? "").split("\n").map((line) => line.trim()).filter((line) => line.length > 0);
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
