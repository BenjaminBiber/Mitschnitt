// Reine Logik für den Bereich „Quellen“: Typen, Gruppierung, Prüfung der Eingabe, Abrufweg und Abrufstatus.
// Die Prüfung spiegelt SourceValidator in Mitschnitt.Core; maßgeblich bleibt die App.

/** Typen in der Reihenfolge von data-model.md › Quelle.type, mit Feldbeschriftung und Beispiel. */
export const SOURCE_TYPES = [
  { type: "HN_STORIES", label: "Hacker News", field: "Mindestpunkte", placeholder: "100" },
  { type: "HN_SHOW", label: "Show HN", field: "Mindestpunkte", placeholder: "30" },
  { type: "GITHUB_SEARCH", label: "GitHub-Suche", field: "Suchanfrage", placeholder: "topic:mcp-server" },
  { type: "YOUTUBE_CHANNEL", label: "YouTube-Kanal", field: "Kanal-ID oder Kanal-Link", placeholder: "UC…" },
  { type: "FEED", label: "RSS-/Atom-Feed", field: "Feed-Adresse", placeholder: "https://…/feed" },
  { type: "PAGE_WATCH", label: "Beobachtete Seite", field: "Seitenadresse", placeholder: "https://…/news" },
  { type: "REDDIT", label: "Reddit", field: "Subreddit", placeholder: "LocalLLaMA" },
  { type: "X_ACCOUNT", label: "X-Account", field: "Account", placeholder: "@AnthropicAI" },
  { type: "X_SEARCH", label: "X-Suche", field: "Suchanfrage", placeholder: "\"built with claude\"" },
];

const MAX_TEXT = 256;
const MAX_POINTS = 100000;

const FETCH_PATHS = {
  DIRECT: "direkt",
  WEB_SEARCH: "Websuche",
  X_API: "X-API",
  REDDIT_API: "Reddit-API",
  TIP: "Tipp",
};

export const typeInfo = (type) => SOURCE_TYPES.find((t) => t.type === type) ?? { type, label: type, field: "Wert", placeholder: "" };

/** Anzeigename: Label, sonst Wert mit Präfix je Typ (r/, @). */
export function sourceName(source) {
  if (source.label) return source.label;
  if (source.type === "REDDIT") return `r/${source.value}`;
  if (source.type === "X_ACCOUNT") return `@${source.value}`;
  if (source.type === "HN_STORIES" || source.type === "HN_SHOW") return `ab ${source.value} Punkten`;
  return source.value;
}

/** Anbieter-Zeichen je Typ aus dem SVG-Vorrat in index.html. */
const SOURCE_MARKS = {
  HN_STORIES: "i-src-hn",
  HN_SHOW: "i-src-hn",
  GITHUB_SEARCH: "i-src-github",
  YOUTUBE_CHANNEL: "i-src-youtube",
  FEED: "i-src-feed",
  PAGE_WATCH: "i-src-page",
  REDDIT: "i-src-reddit",
  X_ACCOUNT: "i-src-x",
  X_SEARCH: "i-src-x",
};

/** Id des Anbieter-Zeichens oder null für unbekannte Typen. */
export const sourceMark = (type) => SOURCE_MARKS[type] ?? null;

/**
 * Name einer Quelle in der Lauf-Ansicht, wo das Zeichen den Anbieter zeigt: wie sourceName, nur Hacker News nennt
 * zusätzlich Stories oder Show HN, weil beide dasselbe Zeichen tragen.
 */
export function runSourceName(source) {
  if (!source.label && (source.type === "HN_STORIES" || source.type === "HN_SHOW")) {
    return `${typeInfo(source.type).label} ab ${source.value} Punkten`;
  }
  return sourceName(source);
}

/** Gruppen [{ type, label, items }] in Typ-Reihenfolge; leere Typen fehlen, unbekannte stehen am Ende. */
export function groupSources(items) {
  const known = SOURCE_TYPES.map((t) => t.type);
  const types = [...known, ...new Set((items ?? []).map((s) => s.type).filter((t) => !known.includes(t)))];
  return types
    .map((type) => ({
      type,
      label: typeInfo(type).label,
      items: (items ?? []).filter((s) => s.type === type)
        .sort((a, b) => sourceName(a).localeCompare(sourceName(b), "de", { sensitivity: "base" })),
    }))
    .filter((group) => group.items.length > 0);
}

/** Abrufweg als Text: letzter tatsächlicher Weg, sonst der übliche des Typs. */
export function fetchPathLabel(source) {
  const usual = FETCH_PATHS[source.fetchPath] ?? source.fetchPath ?? "";
  if (!source.lastFetchPath || source.lastFetchPath === source.fetchPath) return usual;
  return `${FETCH_PATHS[source.lastFetchPath] ?? source.lastFetchPath} (zuletzt), sonst ${usual}`;
}

/** Zustand für die Anzeige: { kind: "off" | "error" | "never" | "ok", label }. */
export function sourceStatus(source) {
  if (!source.enabled) return { kind: "off", label: "Aus" };
  if (source.lastError) return { kind: "error", label: "Fehler beim letzten Abruf" };
  if (!source.lastFetchedAt) return { kind: "never", label: "Noch nicht abgerufen" };
  return { kind: "ok", label: "Abgerufen" };
}

/** Prüft die Eingabe je Typ; gibt eine deutsche Meldung oder null zurück. */
export function validateSource(type, value) {
  const text = String(value ?? "").trim();
  if (!SOURCE_TYPES.some((t) => t.type === type)) return "Bitte einen Quellentyp wählen.";
  if (text.length === 0) return "Bitte einen Wert eintragen.";
  switch (type) {
    case "HN_STORIES":
    case "HN_SHOW":
      return /^\d+$/.test(text) && Number(text) <= MAX_POINTS ? null : `Mindestpunkte als ganze Zahl von 0 bis ${MAX_POINTS} angeben.`;
    case "GITHUB_SEARCH":
    case "X_SEARCH":
      return text.length <= MAX_TEXT ? null : `Die Suchanfrage darf höchstens ${MAX_TEXT} Zeichen lang sein.`;
    case "YOUTUBE_CHANNEL":
      return /^(?:(?:https?:\/\/)?(?:www\.)?youtube\.com\/channel\/)?UC[A-Za-z0-9_-]{22}\/?$/.test(text)
        ? null : "Kanal-ID der Form „UC…“ (24 Zeichen) oder Kanal-Link angeben.";
    case "FEED":
    case "PAGE_WATCH":
      return isHttpUrl(text) ? null : "Vollständige Adresse mit http:// oder https:// angeben.";
    case "REDDIT":
      return /^(?:(?:https?:\/\/)?(?:www\.|old\.)?reddit\.com)?\/?(?:r\/)?[A-Za-z0-9_]{3,21}\/?$/.test(text)
        ? null : "Subreddit-Namen angeben, z. B. LocalLLaMA (3–21 Zeichen, Buchstaben, Ziffern, _).";
    case "X_ACCOUNT":
      return /^(?:(?:https?:\/\/)?(?:www\.)?(?:x|twitter)\.com\/|@)?[A-Za-z0-9_]{1,15}\/?$/.test(text)
        ? null : "X-Account angeben, z. B. @AnthropicAI (bis 15 Zeichen, Buchstaben, Ziffern, _).";
    default:
      return null;
  }
}

/** Höchste Länge einer privaten Feed-Adresse (wie SourcesAddPrivateFeedHandler.MaxUrlLength). */
export const MAX_PRIVATE_URL = 2048;

/** Zeile unter dem Namen eines privaten Feeds; die Adresse selbst kennt die Oberfläche nicht. */
export function privateFeedLabel(source) {
  return source?.host ? `Privater Feed · ${source.host}` : "Privater Feed";
}

/** Prüft die Eingaben für einen privaten Feed: Adresse (wenn verlangt) und Anzeigename; Meldung oder null. */
export function validatePrivateFeed(url, label, { requireLabel = true } = {}) {
  const text = String(url ?? "").trim();
  if (text.length === 0) return "Bitte die persönliche Feed-Adresse eintragen.";
  if (text.length > MAX_PRIVATE_URL) return `Die Adresse darf höchstens ${MAX_PRIVATE_URL} Zeichen lang sein.`;
  if (!isHttpUrl(text)) return "Vollständige Adresse mit http:// oder https:// angeben.";
  if (requireLabel && String(label ?? "").trim().length === 0) return "Bitte einen Anzeigenamen eintragen, z. B. den Namen des Newsletters.";
  return null;
}

/** Liste nach Änderung einer Quelle: ersetzt sie oder hängt sie an. */
export function withSource(data, source) {
  const items = data?.items ?? [];
  const exists = items.some((s) => s.id === source.id);
  return { ...data, items: exists ? items.map((s) => (s.id === source.id ? source : s)) : [...items, source] };
}

/** Liste ohne die gelöschte Quelle. */
export function withoutSource(data, id) {
  return { ...data, items: (data?.items ?? []).filter((s) => s.id !== id) };
}

function isHttpUrl(text) {
  try {
    const url = new URL(text);
    return (url.protocol === "http:" || url.protocol === "https:") && url.hostname.length > 0;
  } catch {
    return false;
  }
}
