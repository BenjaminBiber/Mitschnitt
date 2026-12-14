// Reine Logik der Ersteinrichtung: Schritte, Weiter-Bedingungen, Texte der Claude-Prüfung und Übersicht der schon
// eingetragenen Quellen. Die Quellenvorschläge zum Anhaken stehen in suggestion-format.js.

import { systemTexts } from "./platform.js";

/** Schritte nach contracts/ui-contract.md › Ersteinrichtung; „Fertig“ ist der Abschluss im letzten Schritt. */
export const ONBOARDING_STEPS = [
  { id: "claude", title: "Claude-Konto", icon: "smart_toy" },
  { id: "interests", title: "Themen", icon: "interests" },
  { id: "sources", title: "Quellen", icon: "rss_feed" },
  { id: "projects", title: "Projekte", icon: "folder" },
  { id: "speech", title: "Stimmen", icon: "record_voice_over" },
  { id: "output", title: "Ausgabeordner", icon: "folder_open" },
];

const SOURCE_LABELS = {
  HN_STORIES: "Hacker News", HN_SHOW: "Show HN", GITHUB_SEARCH: "GitHub-Suche", YOUTUBE_CHANNEL: "YouTube-Kanäle",
  FEED: "Feeds", PAGE_WATCH: "Beobachtete Seiten", REDDIT: "Reddit", X_ACCOUNT: "X-Accounts", X_SEARCH: "X-Suchen",
};

/** Anfangszustand des Assistenten aus onboarding.state. */
export function initialWizard(state) {
  return {
    step: 0,
    profile: state?.claudeProfile ?? "standard",
    check: null,
    checking: false,
    speechProvider: state?.elevenLabsConfigured ? (state?.speechProvider ?? "elevenlabs") : "windows",
    outputFolder: state?.outputFolder ?? null,
    busy: false,
    error: null,
  };
}

/** Zahl der ausgewählten Themen aus interests.list, sonst aus onboarding.state. */
export function selectedCount(interests, state) {
  if (Array.isArray(interests?.items)) return interests.items.filter((item) => item.selected).length;
  return Number(state?.selectedInterests ?? 0);
}

/**
 * Ob der Schritt verlassen werden darf, und wenn nicht, warum.
 * ctx: { wizard, interests, state, suggestions, elevenLabsKey, platform }; suggestions ist der Ladezustand von sources.suggestions.
 */
export function stepGate(stepId, { wizard, interests, state, suggestions, elevenLabsKey, platform } = {}) {
  switch (stepId) {
    case "claude":
      if (wizard?.checking) return { ok: false, reason: "Die Prüfung läuft noch …" };
      if (!wizard?.check || wizard.check.profile !== wizard.profile) return { ok: false, reason: "Bitte das gewählte Konto prüfen." };
      return wizard.check.ok ? { ok: true } : { ok: false, reason: "Die Prüfung ist fehlgeschlagen – bitte die Anleitung befolgen und erneut prüfen." };
    case "interests": {
      const min = Number(state?.minInterests ?? 3);
      const count = selectedCount(interests, state);
      return count >= min ? { ok: true } : { ok: false, reason: `Noch ${min - count} ${min - count === 1 ? "Thema" : "Themen"} auswählen (mindestens ${min}).` };
    }
    case "sources":
      if (wizard?.busy) return { ok: false, reason: "Quellen werden eingetragen …" };
      return suggestions?.status === "loading" && !suggestions.data ? { ok: false, reason: "Vorschläge werden geladen …" } : { ok: true };
    case "speech":
      if (wizard?.speechProvider !== "elevenlabs" || state?.elevenLabsConfigured || String(elevenLabsKey ?? "").trim() !== "") return { ok: true };
      return { ok: false, reason: systemTexts(platform).keyMissing };
    default:
      return { ok: true };
  }
}

/** „Schritt 2 von 6 · Themen“. */
export function stepLabel(index) {
  const step = ONBOARDING_STEPS[index];
  return step ? `Schritt ${index + 1} von ${ONBOARDING_STEPS.length} · ${step.title}` : "";
}

/** Darstellung des Ergebnisses von claude.check: { kind: ok|error, title, hint?, detail? }. */
export function checkView(check) {
  if (!check) return null;
  return {
    kind: check.ok ? "ok" : "error",
    title: check.message ?? (check.ok ? "Claude ist bereit." : "Claude ist nicht nutzbar."),
    hint: check.ok ? null : (check.hint ?? null),
    detail: check.ok ? null : (check.detail ?? null),
  };
}

/** Lesbarer Name eines Quellentyps. */
export function sourceTypeLabel(type) {
  return SOURCE_LABELS[type] ?? String(type ?? "");
}

/** Zeilen für „Schon eingetragen“ im Schritt „Quellen wählen“: { label, text, names }. */
export function sourceRows(state) {
  const groups = Array.isArray(state?.sources) ? state.sources : [];
  return groups.map((group) => ({
    label: sourceTypeLabel(group.type),
    text: group.enabled === group.total ? `${group.total} aktiv` : `${group.enabled} von ${group.total} aktiv`,
    names: Array.isArray(group.labels) ? group.labels : [],
  }));
}

/** Nutzdaten für onboarding.complete. */
export function completePayload(wizard, elevenLabsKey) {
  const key = String(elevenLabsKey ?? "").trim();
  return {
    claudeProfile: wizard.profile,
    speechProvider: wizard.speechProvider,
    elevenLabsKey: wizard.speechProvider === "elevenlabs" && key !== "" ? key : null,
    outputFolder: wizard.outputFolder ?? null,
  };
}
