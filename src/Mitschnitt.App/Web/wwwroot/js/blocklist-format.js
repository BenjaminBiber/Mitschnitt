// Reine Logik für die Sperrliste (spec.md › FR-056): Arten, Anzeige, Vorprüfung der Eingabe und Vorschläge zum Sperren
// aus den Adressen eines Themas. Die Normalisierung spiegelt SourceBlockNormalizer in Mitschnitt.Core nur grob;
// maßgeblich bleibt die App.

/** Arten in der Reihenfolge von data-model.md › source_blocks.kind, mit Feldbeschriftung und Beispiel. */
export const BLOCK_KINDS = [
  { kind: "DOMAIN", label: "Domain", field: "Domain oder Adresse", placeholder: "beispiel.de", hint: "Sperrt auch alle Unterdomains." },
  { kind: "X_ACCOUNT", label: "X-Konto", field: "Konto", placeholder: "@konto", hint: "" },
  { kind: "SUBREDDIT", label: "Subreddit", field: "Subreddit", placeholder: "r/LocalLLaMA", hint: "" },
  { kind: "GITHUB_OWNER", label: "GitHub-Nutzer oder -Organisation", field: "Nutzer oder Organisation", placeholder: "octocat", hint: "" },
];

/** Quellentypen, die „Quelle sperren“ anbietet (siehe SourceBlockCatalog.BlockFor). */
const BLOCKABLE_TYPES = new Set(["REDDIT", "X_ACCOUNT", "FEED", "PAGE_WATCH"]);

const X_RESERVED = new Set(["i", "home", "search", "explore", "hashtag", "intent", "share", "settings", "notifications", "messages", "compose", "login"]);
const GITHUB_RESERVED = new Set(["topics", "search", "features", "marketplace", "explore", "settings", "about", "login", "join", "sponsors",
  "collections", "trending", "apps", "enterprise", "pricing", "notifications", "pulls", "issues", "codespaces", "new", "site", "security"]);

export const blockKindInfo = (kind) => BLOCK_KINDS.find((k) => k.kind === kind) ?? { kind, label: kind, field: "Wert", placeholder: "", hint: "" };

/** Anzeige einer Sperre: "beispiel.de", "@konto", "r/sub", "github.com/org". */
export function blockLabel(block) {
  const value = block?.value ?? "";
  switch (block?.kind) {
    case "X_ACCOUNT": return `@${value}`;
    case "SUBREDDIT": return `r/${value}`;
    case "GITHUB_OWNER": return `github.com/${value}`;
    default: return value;
  }
}

/** Ob „Quelle sperren“ an einer Quelle angeboten wird. */
export const sourceBlockable = (source) => BLOCKABLE_TYPES.has(source?.type) && !source?.blocked;

/** Vorprüfung einer Eingabe; gibt die Meldung zurück oder null. */
export function validateBlock(kind, value) {
  const text = (value ?? "").trim();
  if (!BLOCK_KINDS.some((k) => k.kind === kind)) return "Bitte eine Art wählen.";
  if (text === "") return "Bitte einen Wert eintragen.";
  switch (kind) {
    case "DOMAIN":
      return domainOf(text) ? null : "Domain angeben, z. B. beispiel.de oder https://beispiel.de/.";
    case "X_ACCOUNT":
      return /^(?:(?:https?:\/\/)?(?:(?:www|mobile)\.)?(?:x|twitter)\.com\/|@)?[A-Za-z0-9_]{1,15}(?:[/?#].*)?$/i.test(text)
        ? null : "X-Konto angeben, z. B. @konto (bis 15 Zeichen, Buchstaben, Ziffern, _).";
    case "SUBREDDIT":
      return /^(?:(?:https?:\/\/)?(?:(?:www|old|new|m)\.)?reddit\.com)?\/?(?:r\/)?[A-Za-z0-9_]{3,21}(?:[/?#].*)?$/i.test(text)
        ? null : "Subreddit angeben, z. B. r/LocalLLaMA (3–21 Zeichen, Buchstaben, Ziffern, _).";
    default:
      return /^(?:(?:https?:\/\/)?(?:www\.)?github\.com\/(?:orgs\/|users\/)?|@)?[A-Za-z0-9][A-Za-z0-9-]{0,38}(?:[/?#].*)?$/i.test(text)
        ? null : "GitHub-Nutzer oder -Organisation angeben, z. B. octocat.";
  }
}

/**
 * Was sich aus den Adressen eines Themas sperren lässt: je Adresse zuerst das Konto (Subreddit, X-Konto, GitHub-Owner),
 * dann die Domain; ohne Dubletten und ohne schon Gesperrtes aus blocks.
 */
export function blockOptionsForUrls(urls, blocks = []) {
  const known = new Set((blocks ?? []).map((b) => `${b.kind}:${b.value}`));
  const options = [];
  const add = (kind, value) => {
    const key = `${kind}:${value}`;
    if (!value || known.has(key)) return;
    known.add(key);
    options.push({ kind, value, label: blockLabel({ kind, value }) });
  };
  for (const raw of Array.isArray(urls) ? urls : []) {
    const url = parseHttp(raw);
    if (!url) continue;
    const host = hostOf(url);
    if (!host) continue;
    const account = accountOf(host, url);
    if (account) add(account.kind, account.value);
    add("DOMAIN", host);
  }
  return options;
}

/** Liste nach dem Hinzufügen einer Sperre, sortiert nach Art und Wert. */
export function withBlock(data, block) {
  const items = (data?.items ?? []).filter((b) => b.id !== block.id);
  items.push(block);
  const order = (kind) => BLOCK_KINDS.findIndex((k) => k.kind === kind);
  items.sort((a, b) => order(a.kind) - order(b.kind) || a.value.localeCompare(b.value));
  return { ...data, items };
}

/** Liste ohne die aufgehobene Sperre. */
export function withoutBlock(data, id) {
  return { ...data, items: (data?.items ?? []).filter((b) => b.id !== id) };
}

function parseHttp(value) {
  if (typeof value !== "string") return null;
  try {
    const url = new URL(value.trim());
    return url.protocol === "http:" || url.protocol === "https:" ? url : null;
  } catch {
    return null;
  }
}

function domainOf(text) {
  const url = parseHttp(text.includes("://") ? text : `http://${text.replace(/^\/+/, "")}`);
  return url ? hostOf(url) : null;
}

// Host wie in SourceBlockNormalizer: klein, ohne Schlusspunkt und "www.", Punycode (macht URL), mindestens ein Punkt.
function hostOf(url) {
  const host = url.hostname.replace(/\.$/, "").replace(/^www\./, "");
  return /^(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])$/.test(host) && !/^[\d.]+$/.test(host) ? host : null;
}

function accountOf(host, url) {
  const segments = url.pathname.split("/").filter(Boolean).map((s) => decodeURIComponent(s).toLowerCase());
  const on = (domain) => host === domain || host.endsWith(`.${domain}`);
  if (on("reddit.com")) {
    return segments[0] === "r" && segments[1] ? { kind: "SUBREDDIT", value: segments[1] } : null;
  }
  if (on("x.com") || on("twitter.com")) {
    return segments[0] && !X_RESERVED.has(segments[0]) ? { kind: "X_ACCOUNT", value: segments[0].replace(/^@/, "") } : null;
  }
  if (host === "github.com") {
    const index = segments.length >= 2 && (segments[0] === "orgs" || segments[0] === "users") ? 1 : 0;
    return segments[index] && !GITHUB_RESERVED.has(segments[index]) ? { kind: "GITHUB_OWNER", value: segments[index] } : null;
  }
  return null;
}
