// Übersicht: Kacheln nächster Termin, letzter Lauf, Monatsverbrauch, offene Tipps, letzte Folge mit Player; Detail eines Laufs unter #/overview/run/<id>.
import { el, icon, badge, emptyState, loadingState, errorState } from "../ui.js";
import { cassetteInfo } from "../cassette.js";
import { buildRoute } from "../router.js";
import { formatDateTime, formatDuration, formatElapsed, formatNumber, formatPercent, formatUsd } from "../format.js";
import { canRetryRun, headerStatus, isProblemRunStatus, progressText, runStatusLabel, stepLabel, stepStatusLabel } from "../run-status.js";
import { episodeBadges, topicCountLabel } from "../episode-format.js";

const TRIGGER_LABELS = { SCHEDULED: "Termin", CATCH_UP: "Nachgeholt", MANUAL: "Von Hand" };

const runId = (route) => (route.params[0] === "run" ? Number(route.params[1]) : null);

export const overviewView = {
  /** Zustandsteile, deren Änderung die Ansicht neu zeichnet. */
  keys: (route) => (runId(route) ? ["run"] : ["status"]),

  enter(ctx, route) {
    const id = runId(route);
    if (id) ctx.actions.loadRun(id);
    else ctx.actions.loadStatus();
  },

  render(state, ctx) {
    const id = runId(state.route);
    return id ? renderRun(state.run, id, ctx) : renderTiles(state.status, ctx);
  },
};

function renderTiles(loadable, ctx) {
  const status = loadable?.data;
  if (!status) {
    if (loadable?.status === "error") {
      return errorState(`Status nicht verfügbar: ${loadable.error.message}`, { label: "Erneut versuchen", run: ctx.actions.loadStatus });
    }
    return loadingState("Lade Übersicht …");
  }

  const latest = status.latestEpisode;
  return el("div", { class: "overview" },
    el("div", { class: "tiles" }, nextTile(status, ctx), lastRunTile(status, ctx), usageTile(status.usage), tipsTile(status.openTips)),
    latest ? latestEpisode(latest, ctx)
      : emptyState("Noch keine Folge – jetzt erzeugen", status.activeRun ? null : { label: "Folge jetzt erzeugen", run: ctx.actions.startRun }));
}

function nextTile(status, ctx) {
  let value;
  if (status.activeRun?.status === "PAUSED") value = `Pausiert${status.activeRun.message ? `: ${status.activeRun.message}` : ""}`;
  else if (status.activeRun) value = progressText(status.activeRun);
  else if (!status.enabled) value = "Abgeschaltet";
  else value = status.nextRunAt ? formatDateTime(status.nextRunAt) : "Kein Termin";
  const label = status.activeRun ? "Aktueller Lauf" : "Nächster Termin";
  return el("section", { class: "tile" }, el("span", { class: "tile__label" }, label), el("span", { class: "tile__value tile__value--small" }, value),
    canRetryRun(status.activeRun?.status) ? retryButton(ctx) : null);
}

/** Knopf „Lauf erneut anstoßen“ (run.retry). */
function retryButton(ctx) {
  return el("button", { class: "button", type: "button", "data-action": "retry-run", onclick: () => ctx.actions.retryRun() },
    icon("replay"), " Lauf erneut anstoßen");
}

function lastRunTile(status, ctx) {
  const last = status.lastRun;
  if (!last) {
    return el("section", { class: "tile" }, el("span", { class: "tile__label" }, "Letzter Lauf"), el("span", { class: "tile__value tile__value--small" }, "Noch keiner"));
  }
  const problem = isProblemRunStatus(last.status);
  return el("section", { class: `tile${problem ? " tile--error" : ""}` },
    el("span", { class: "tile__label" }, "Letzter Lauf"),
    el("span", { class: "tile__value tile__value--small" }, runStatusLabel(last.status)),
    el("span", { class: "muted" }, formatDateTime(last.finishedAt ?? last.startedAt)),
    last.message ? el("span", { class: problem ? "tile__error" : "muted" }, last.message) : null,
    el("a", { href: buildRoute("overview", "run", last.id) }, "Lauf ansehen"),
    canRetryRun(last.status, status.activeRun) ? retryButton(ctx) : null);
}

function usageTile(usage) {
  const tile = (...children) => el("section", { class: "tile" }, el("span", { class: "tile__label" }, "Monatsverbrauch"), ...children);
  if (!usage) return tile(el("span", { class: "tile__value tile__value--small" }, "–"));
  const percent = (value) => (value === null || value === undefined ? "kein Limit" : formatPercent(value / 100));
  return tile(
    el("span", { class: "tile__value tile__value--small" }, `Claude ${formatUsd(usage.claudeCostUsd)}`),
    el("span", { class: "muted" }, `${formatNumber(usage.claudeCalls)} Aufrufe`),
    el("span", { class: "muted" }, `ElevenLabs ${percent(usage.elevenlabsPercent)} · X ${percent(usage.xPercent)}`),
    el("a", { href: buildRoute("usage") }, "Verbrauch ansehen"));
}

function tipsTile(openTips) {
  return el("section", { class: "tile" },
    el("span", { class: "tile__label" }, "Offene Tipps"),
    el("span", { class: "tile__value" }, formatNumber(openTips ?? 0)),
    el("a", { href: buildRoute("tips") }, "Tipps ansehen"));
}

/** Letzte Folge: links Bandnummer, Titel und Hook, rechts das Deck mit derselben Kassette wie im Archiv. */
function latestEpisode(episode, ctx) {
  return el("section", { class: "latest" },
    el("div", { class: "latest__meta" },
      el("span", { class: "tile__label" }, "Letzte Folge"),
      el("span", { class: "latest__num", "aria-hidden": "true" }, cassetteInfo(episode).no),
      el("h2", { class: "latest__title" }, el("a", { class: "latest__link", href: buildRoute("episodes", episode.id) }, episode.title)),
      el("div", { class: "card__meta" },
        el("span", {}, formatDateTime(episode.createdAt)),
        el("span", {}, topicCountLabel(episode.topicCount)),
        episode.durationSeconds ? el("span", {}, formatDuration(episode.durationSeconds)) : null,
        ...episodeBadges(episode).map(badge)),
      episode.hook ? el("p", { class: "latest__hook" }, episode.hook) : null),
    episode.isNothing ? null : ctx.players.get(episode));
}

function renderRun(loadable, id, ctx) {
  const back = el("a", { class: "back-link", href: buildRoute("overview") }, icon("arrow_back"), "Zur Übersicht");
  const run = loadable?.data?.id === id ? loadable.data : null;
  if (!run) {
    if (loadable?.status === "error") {
      return el("div", { class: "detail" }, back, errorState(loadable.error.message, { label: "Erneut versuchen", run: () => ctx.actions.loadRun(id) }));
    }
    return el("div", { class: "detail" }, back, loadingState("Lade Lauf …"));
  }

  const view = headerStatus({ enabled: true, lastRun: { id: run.id, status: run.status, message: run.notes.at(-1) } });
  return el("div", { class: "detail" },
    back,
    el("h2", {}, `Lauf ${run.id} – ${runStatusLabel(run.status)}`),
    el("div", { class: "card__meta" },
      el("span", {}, TRIGGER_LABELS[run.trigger] ?? run.trigger),
      el("span", {}, `Beginn ${formatDateTime(run.startedAt)}`),
      run.finishedAt ? el("span", {}, `Ende ${formatDateTime(run.finishedAt)}`) : null,
      run.claudeProfile ? el("span", {}, `Claude-Profil ${run.claudeProfile}`) : null),
    view.kind === "error" ? el("p", { class: "tile__error", role: "alert" }, view.text) : null,
    canRetryRun(run.status) ? retryButton(ctx) : null,
    run.episodeId ? el("a", { href: buildRoute("episodes", run.episodeId) }, icon("podcasts"), " Zur Folge") : null,
    notesSection(run.notes),
    stepsSection(run.steps),
    usageSection(run.usage));
}

function notesSection(notes) {
  if (!notes?.length) return null;
  return el("section", { class: "section" }, el("h3", {}, "Hinweise"), el("ul", { class: "notes" }, notes.map((note) => el("li", {}, note))));
}

function stepsSection(steps) {
  if (!steps?.length) return el("section", { class: "section" }, el("h3", {}, "Schritte"), el("p", { class: "muted" }, "Noch kein Schritt begonnen."));
  return el("section", { class: "section" }, el("h3", {}, "Schritte"),
    el("table", { class: "table" },
      el("thead", {}, el("tr", {}, el("th", {}, "Schritt"), el("th", {}, "Teil"), el("th", {}, "Zustand"), el("th", {}, "Versuche"), el("th", {}, "Hinweis"))),
      el("tbody", {}, steps.map((s) => el("tr", { class: s.status === "FAILED" ? "table__row--error" : null },
        el("td", {}, stepLabel(s.step)), el("td", {}, s.itemKey || "–"), el("td", {}, stepStatusLabel(s.status)),
        el("td", {}, formatNumber(s.attempts)), el("td", {}, s.error ?? ""))))));
}

function usageSection(usage) {
  if (!usage?.length) return null;
  return el("section", { class: "section" }, el("h3", {}, "Claude-Verbrauch"),
    el("table", { class: "table" },
      el("thead", {}, el("tr", {}, el("th", {}, "Schritt"), el("th", {}, "Aufrufe"), el("th", {}, "Tokens ein/aus"), el("th", {}, "Websuchen"),
        el("th", {}, "Kosten"), el("th", {}, "Dauer"))),
      el("tbody", {}, usage.map((u) => el("tr", {},
        el("td", {}, stepLabel(u.step)), el("td", {}, formatNumber(u.calls)),
        el("td", {}, `${formatNumber(u.inputTokens)} / ${formatNumber(u.outputTokens)}`), el("td", {}, formatNumber(u.webSearches)),
        el("td", {}, u.reportedCostUsd === null || u.reportedCostUsd === undefined ? "–" : formatUsd(u.reportedCostUsd)),
        el("td", {}, formatElapsed(u.durationMs)))))));
}
