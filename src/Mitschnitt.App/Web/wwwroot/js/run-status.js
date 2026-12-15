// Zustand und Texte rund um Läufe: Kopfzeile, Übersicht und Ereignisse run.progress / run.finished. Ohne DOM.
import { formatDateTime } from "./format.js";

/** Schritte nach contracts/pipeline-schritte.md als Tätigkeit für die Kopfzeile. */
export const STEP_LABELS = {
  PRECHECK: "Vorprüfung",
  COLLECT_DIRECT: "Sammle Quellen",
  COLLECT_WEB: "Durchsuche Reddit und X",
  COLLECT_X_API: "Frage X ab",
  MERGE: "Führe zusammen",
  PREFILTER: "Bewerte vor",
  SELECT: "Wähle Themen",
  ANALYZE: "Analysiere",
  SUGGEST: "Suche Einsatzideen",
  SCRIPT: "Schreibe Skript",
  SPEECH: "Vertone",
  FINALIZE: "Schließe ab",
};

/** Zustände eines Laufs (runs.status). */
export const RUN_STATUS_LABELS = {
  RUNNING: "läuft",
  PAUSED: "pausiert",
  SUCCEEDED: "erfolgreich",
  PARTIAL: "mit Hinweisen",
  NOTHING: "Flaute",
  FAILED: "abgebrochen",
  BLOCKED: "blockiert",
};

/** Zustände eines Schritts (run_steps.status). */
export const STEP_STATUS_LABELS = {
  PENDING: "wartet",
  RUNNING: "läuft",
  PAUSED: "pausiert",
  DONE: "erledigt",
  SKIPPED: "übersprungen",
  FAILED: "fehlgeschlagen",
};

const ACTIVE = new Set(["RUNNING", "PAUSED"]);
const PROBLEM = new Set(["FAILED", "BLOCKED"]);

export const stepLabel = (step) => STEP_LABELS[step] ?? step ?? "";
export const runStatusLabel = (status) => RUN_STATUS_LABELS[status] ?? status ?? "–";
export const stepStatusLabel = (status) => STEP_STATUS_LABELS[status] ?? status ?? "–";
export const isActiveRunStatus = (status) => ACTIVE.has(status);
export const isProblemRunStatus = (status) => PROBLEM.has(status);

/** "Analysiere 3/6" bzw. "Analysiere" oder "Lauf startet". */
export function progressText(run) {
  if (!run?.step) return "Lauf startet";
  return [stepLabel(run.step), run.item].filter(Boolean).join(" ");
}

/**
 * Text und Art der Kopfzeile aus status.get (contracts/ui-contract.md › Hauptfenster):
 * nächster Termin, aktiver Schritt mit Fortschritt oder Fehlerhinweis mit Lauf.
 * Rückgabe { kind: "running"|"paused"|"error"|"off"|"idle", text, runId? }.
 */
export function headerStatus(status, { timeZone } = {}) {
  if (!status) return { kind: "idle", text: "" };
  const active = status.activeRun;
  if (active && active.status === "PAUSED") {
    return { kind: "paused", text: `Lauf pausiert${active.message ? `: ${active.message}` : ""}`, runId: active.runId };
  }
  if (active) {
    return { kind: "running", text: `${active.kind === "OVERVIEW" ? "Überblick" : "Lauf"}: ${progressText(active)}`, runId: active.runId };
  }
  const last = status.lastRun;
  if (last && isProblemRunStatus(last.status)) {
    const reason = last.message ? `: ${last.message}` : "";
    return { kind: "error", text: `Letzter Lauf ${runStatusLabel(last.status)}${reason}`, runId: last.id };
  }
  // Ein gescheiterter Überblicks-Lauf meldet sich nicht, er steht hier und in der Übersicht.
  const overview = status.overview?.lastRun;
  if (overview && isProblemRunStatus(overview.status)) {
    return { kind: "error", text: `Überblick nicht aktualisiert${overview.message ? `: ${overview.message}` : ""}`, runId: overview.id };
  }
  if (!status.enabled) return { kind: "off", text: "Mitschnitt ist abgeschaltet" };
  if (status.nextRunAt) return { kind: "idle", text: `Nächste Folge ${formatDateTime(status.nextRunAt, { timeZone })}` };
  return { kind: "idle", text: "Kein Termin geplant" };
}

/** „Folge jetzt erzeugen“ ist möglich, sobald die Ersteinrichtung fertig ist, solange kein Lauf aktiv ist und kein Start läuft. */
export function canStartRun(status, starting = false) {
  return !starting && !status?.activeRun && status?.onboardingCompleted !== false;
}

/**
 * „Lauf erneut anstoßen“ (run.retry) für einen Lauf im Zustand runStatus: ein pausierter Lauf versucht es sofort wieder,
 * nach Abbruch oder Blockade startet ein neuer Lauf – dann nur, solange kein anderer Lauf aktiv ist.
 */
export function canRetryRun(runStatus, activeRun = null, starting = false) {
  if (starting) return false;
  if (runStatus === "PAUSED") return true;
  return isProblemRunStatus(runStatus) && !activeRun;
}

/** Übernimmt ein Ereignis run.progress in den Status. */
export function applyProgress(status, event) {
  if (!event || typeof event.runId !== "number") return status;
  if (!isActiveRunStatus(event.status)) return applyFinished(status, event);
  const previous = status?.activeRun?.runId === event.runId ? status.activeRun : null;
  const activeRun = {
    runId: event.runId,
    kind: event.kind ?? previous?.kind ?? "PODCAST",
    status: event.status,
    // Eine Pause meldet keinen Schritt; der zuletzt bekannte bleibt stehen.
    step: event.step ?? previous?.step ?? null,
    item: event.step ? event.item ?? null : previous?.item ?? null,
    stepStatus: event.stepStatus ?? previous?.stepStatus ?? null,
    message: event.message ?? null,
  };
  return { ...status, activeRun };
}

/** Übernimmt ein Ereignis run.finished { runId, kind, status, episodeId?, message? } in den Status. */
export function applyFinished(status, event) {
  if (!event || typeof event.runId !== "number") return status;
  const isOverview = event.kind === "OVERVIEW";
  const before = isOverview ? status?.overview?.lastRun : status?.lastRun;
  const previous = before?.id === event.runId ? before : null;
  const activeRun = status?.activeRun?.runId === event.runId ? null : status?.activeRun ?? null;
  const lastRun = {
    ...previous,
    id: event.runId,
    status: event.status,
    episodeId: event.episodeId ?? previous?.episodeId ?? null,
    message: event.message ?? previous?.message ?? null,
  };
  return isOverview ? { ...status, activeRun, overview: { ...status?.overview, lastRun } } : { ...status, activeRun, lastRun };
}
