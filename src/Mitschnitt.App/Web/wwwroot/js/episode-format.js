// Aufbereitung von Folgen und Themen für Karten und Detail (contracts/ui-contract.md › Folgen). Ohne DOM.
// Inhalte stammen aus Quellen und sind Daten: Links nur mit http(s), Audio nur vom Medien-Host.

// WPF-App: eigener Host für den Medienordner. Avalonia-Hülle: derselbe Ursprung wie die Seite, Pfad /media/.
const MEDIA_ORIGIN = "https://media.mitschnitt.invalid";
const MEDIA_PATH = "/media/";

const LINK_TYPES = {
  REPO: { label: "Repository", icon: "code" },
  DEMO: { label: "Demo", icon: "play_circle" },
  DOCS: { label: "Dokumentation", icon: "menu_book" },
  ARTICLE: { label: "Artikel", icon: "article" },
  VIDEO: { label: "Video", icon: "smart_display" },
  OTHER: { label: "Link", icon: "link" },
};

/** URL nur, wenn sie absolut mit http oder https ist; sonst null. */
export function safeHttpUrl(value) {
  if (typeof value !== "string" || value.trim() === "") return null;
  try {
    const url = new URL(value.trim());
    return url.protocol === "https:" || url.protocol === "http:" ? url.href : null;
  } catch {
    return null;
  }
}

/**
 * Audio-URL nur unter https://media.mitschnitt.invalid/ oder unter /media/ des eigenen Ursprungs (pageOrigin,
 * Standard: Ursprung der Seite); sonst null. Relative Adressen werden gegen den eigenen Ursprung aufgelöst.
 */
export function safeMediaUrl(value, pageOrigin = globalThis.location?.origin) {
  if (typeof value !== "string" || value.trim() === "") return null;
  const own = typeof pageOrigin === "string" && /^https?:\/\//.test(pageOrigin) ? pageOrigin : null;
  try {
    const url = own ? new URL(value, own) : new URL(value);
    if (url.origin === MEDIA_ORIGIN) return url.pathname.length > 1 ? url.href : null;
    return own && url.origin === own && url.pathname.startsWith(MEDIA_PATH) && url.pathname.length > MEDIA_PATH.length ? url.href : null;
  } catch {
    return null;
  }
}

/** Host ohne "www." für die Anzeige von Quellen, z. B. "github.com". */
export function hostLabel(value) {
  const url = safeHttpUrl(value);
  return url ? new URL(url).hostname.replace(/^www\./, "") : "";
}

/** "Keine Themen", "1 Thema", "4 Themen". */
export function topicCountLabel(count) {
  const n = Number.isInteger(count) && count > 0 ? count : 0;
  if (n === 0) return "Keine Themen";
  return n === 1 ? "1 Thema" : `${n} Themen`;
}

/** Kennzeichen einer Folge für Karte und Detail: [{ label, kind }]. */
export function episodeBadges(episode) {
  const badges = [];
  if (episode?.isNothing) badges.push({ label: "Flaute", kind: "muted" });
  if (episode?.kind === "SHORT") badges.push({ label: "Kurzfolge", kind: "muted" });
  if (episode?.usesFallbackVoice) badges.push({ label: "Ersatzstimme", kind: "warn" });
  if (episode && !episode.isNothing && !episode.audioUrl) badges.push({ label: "Nur Text", kind: "muted" });
  return badges;
}

/** Eine Kurzmeldung statt eines vertieften Themas. */
export const isBrief = (topic) => topic?.depth === "BRIEF";

/** Kanal eines Themas oder null (ältere Folgen, Tipp ohne Kanal). */
export const topicChannel = (topic) => (typeof topic?.channelName === "string" && topic.channelName.trim() !== "" ? topic.channelName : null);

/** Hinweis auf Kanäle ohne Platz in der Folge oder null. */
export function missingChannelsText(channels) {
  const names = (Array.isArray(channels) ? channels : []).filter((name) => typeof name === "string" && name.trim() !== "");
  return names.length === 0 ? null : `Diesmal ohne Platz: ${names.join(", ")}`;
}

/** "3 Themen, 2 kurz" für die Daten einer Folge; ohne Kurzmeldungen wie topicCountLabel. */
export function topicMixLabel(topics) {
  const brief = topics.filter(isBrief).length;
  return brief === 0 ? topicCountLabel(topics.length) : `${topicCountLabel(topics.length)}, ${brief} kurz`;
}

/** Kennzeichen eines Themas: Kurzmeldung, Hauptthema, Showcase, Update, Tipp. */
export function topicBadges(topic) {
  const badges = [];
  if (isBrief(topic)) badges.push({ label: "Kurzmeldung", kind: "muted" });
  else if (topicChannel(topic)) badges.push({ label: "Vertieft", kind: "muted" });
  if (topic?.isMain) badges.push({ label: "Hauptthema", kind: "accent" });
  if (topic?.isShowcase) badges.push({ label: "Showcase", kind: "accent" });
  if (topic?.isUpdate) badges.push({ label: "Update", kind: "muted" });
  if (topic?.isTip) badges.push({ label: "Tipp", kind: "muted" });
  return badges;
}

/** Belege [{ text, url }] mit gültiger Quelle oder ohne Link. */
export function topicFacts(topic) {
  return (Array.isArray(topic?.facts) ? topic.facts : [])
    .filter((fact) => fact && typeof fact.text === "string" && fact.text.trim() !== "")
    .map((fact) => ({ text: fact.text, url: safeHttpUrl(fact.sourceUrl) }));
}

/** Hintergrund [{ question, answer, url }] aus allgemeinen Quellen; nur mit Frage, Antwort und gültigem Beleg. */
export function topicBackground(topic) {
  const text = (value) => typeof value === "string" && value.trim() !== "";
  return (Array.isArray(topic?.background) ? topic.background : []).flatMap((item) => {
    const url = safeHttpUrl(item?.sourceUrl);
    if (!url || !text(item.question) || !text(item.answer)) return [];
    return [{ question: item.question, answer: item.answer, url }];
  });
}

/** Ressourcenlinks [{ url, label, typeLabel, icon }]; ungültige fallen weg. */
export function topicLinks(topic) {
  return (Array.isArray(topic?.links) ? topic.links : []).flatMap((link) => {
    const url = safeHttpUrl(link?.url);
    if (!url) return [];
    const type = LINK_TYPES[link.type] ?? LINK_TYPES.OTHER;
    const label = typeof link.label === "string" && link.label.trim() !== "" ? link.label : hostLabel(url);
    return [{ url, label, typeLabel: type.label, icon: type.icon }];
  });
}

/** Quellenlinks [{ url, label }] ohne Dubletten. */
export function topicSources(topic) {
  const seen = new Set();
  return (Array.isArray(topic?.sourceUrls) ? topic.sourceUrls : []).flatMap((value) => {
    const url = safeHttpUrl(value);
    if (!url || seen.has(url)) return [];
    seen.add(url);
    return [{ url, label: hostLabel(url) }];
  });
}

/** Offene Fragen als Texte. */
export function topicQuestions(topic) {
  return (Array.isArray(topic?.openQuestions) ? topic.openQuestions : []).filter((q) => typeof q === "string" && q.trim() !== "");
}

/** Einsatzvorschlag { project, area, idea, benefit } oder null. */
export function topicSuggestion(topic) {
  const s = topic?.suggestion;
  if (!s || typeof s !== "object" || typeof s.idea !== "string" || s.idea.trim() === "") return null;
  const text = (value) => (typeof value === "string" && value.trim() !== "" ? value : null);
  return { project: text(s.projectName), area: text(s.area), idea: s.idea, benefit: text(s.benefit) };
}

/** Skriptzeilen [{ section: "dialogue"|"closing", speaker: "A"|"B"|null, text }]. */
export function scriptLines(script) {
  const lines = [];
  for (const line of Array.isArray(script?.dialogue) ? script.dialogue : []) {
    if (typeof line?.text !== "string" || line.text.trim() === "") continue;
    lines.push({ section: "dialogue", speaker: line.speaker === "B" ? "B" : "A", text: line.text });
  }
  for (const line of Array.isArray(script?.closing) ? script.closing : []) {
    if (typeof line?.text !== "string" || line.text.trim() === "") continue;
    lines.push({ section: "closing", speaker: null, text: line.text });
  }
  return lines;
}

/** Neuer Bewertungswert beim Klick auf einen Daumen: derselbe Daumen nimmt die Bewertung zurück (null). */
export function nextRating(current, clicked) {
  return current === clicked ? null : clicked;
}

/** Setzt Bewertung ("UP", "DOWN" oder null) und Grund eines Themas im geladenen Folgendetail { topics }. */
export function withTopicRating(detail, topicId, rating, ratingReason = null) {
  if (!detail || !Array.isArray(detail.topics)) return detail;
  return { ...detail, topics: detail.topics.map((t) => (t.id === topicId ? { ...t, rating, ratingReason } : t)) };
}

/** Entfernt eine Folge aus einer geladenen Liste { items }. */
export function withoutEpisode(list, id) {
  if (!list || !Array.isArray(list.items)) return list;
  return { ...list, items: list.items.filter((item) => item.id !== id) };
}
