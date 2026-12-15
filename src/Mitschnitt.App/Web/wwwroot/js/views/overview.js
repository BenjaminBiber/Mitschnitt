// Übersicht: flache Kennzahlen-Leiste (nächster Termin, letzter Lauf, Monatsverbrauch, offene Tipps) und die letzte Folge
// als Kassette, die in den Beitrag führt; Detail eines Laufs unter #/overview/run/<id>.
import { el, icon, badge, sprite, kpi, emptyState, loadingState, errorState } from "../ui.js";
import { buildCassette, cassetteInfo } from "../cassette.js";
import { dressTape, handTape, loadTape3d } from "../tape-art.js";
import { buildRoute } from "../router.js";
import { formatDateTime, formatDuration, formatElapsed, formatNumber, formatPercent, formatShortDateTime, formatUsd } from "../format.js";
import { canRetryRun, headerStatus, isProblemRunStatus, progressText, runStatusLabel, stepLabel, stepStatusLabel } from "../run-status.js";
import { episodeBadges, topicCountLabel } from "../episode-format.js";
import { runSourceName, sourceMark, typeInfo } from "../source-format.js";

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
    return id ? renderRun(state.run, id, ctx) : renderOverview(state.status, ctx);
  },
};

function renderOverview(loadable, ctx) {
  const status = loadable?.data;
  if (!status) {
    if (loadable?.status === "error") {
      return errorState(`Status nicht verfügbar: ${loadable.error.message}`, { label: "Erneut versuchen", run: ctx.actions.loadStatus });
    }
    return loadingState("Lade Übersicht …");
  }

  const latest = status.latestEpisode;
  return el("div", { class: "overview" },
    status.activeChannels === 0 ? el("p", { class: "tile__error", role: "status" }, "Kein Themenkanal ist aktiv – Läufe sammeln nichts. ",
      el("a", { class: "header__link", href: buildRoute("interests") }, "Themen öffnen")) : null,
    el("div", { class: `kpis${status.overview ? " kpis--5" : ""}` },
      nextKpi(status, ctx), lastRunKpi(status, ctx), digestKpi(status.overview), usageKpi(status.usage), tipsKpi(status.openTips)),
    latest ? latestEpisode(latest)
      : emptyState("Noch keine Folge – jetzt erzeugen", status.activeRun ? null : { label: "Folge jetzt erzeugen", run: ctx.actions.startRun }));
}

/** Knopf „Lauf erneut anstoßen“ (run.retry). */
function retryButton(ctx) {
  return el("button", { class: "button", type: "button", "data-action": "retry-run", onclick: () => ctx.actions.retryRun() },
    icon("replay"), " Lauf erneut anstoßen");
}

/** Ohne Lauf der nächste Termin, sonst der aktive Schritt; ein laufender Lauf zeigt unten den wandernden Strich. */
function nextKpi(status, ctx) {
  const active = status.activeRun;
  if (active) {
    const paused = active.status === "PAUSED";
    return kpi({
      label: active.kind === "OVERVIEW" ? "Überblicks-Lauf" : "Aktueller Lauf",
      value: paused ? `Pausiert${active.message ? `: ${active.message}` : ""}` : progressText(active),
      sub: `Lauf ${active.runId}`,
      href: buildRoute("overview", "run", active.runId),
      extra: [paused ? null : el("i", { class: "kpi__bar", "aria-hidden": "true" }), active.kind !== "OVERVIEW" && canRetryRun(active.status) ? retryButton(ctx) : null],
    });
  }
  return kpi({
    label: "Nächster Termin",
    value: !status.enabled ? "Abgeschaltet" : status.nextRunAt ? formatDateTime(status.nextRunAt) : "Kein Termin",
    sub: status.enabled ? "Nach Zeitplan" : "Hauptschalter ist aus",
    href: buildRoute("settings", status.enabled ? "schedule" : "general"),
  });
}

function lastRunKpi(status, ctx) {
  const last = status.lastRun;
  if (!last) return kpi({ label: "Letzter Lauf", value: "Noch keiner", sub: "Der erste Lauf startet zum Termin" });
  const problem = isProblemRunStatus(last.status);
  const when = last.finishedAt ?? last.startedAt;
  return kpi({
    label: "Letzter Lauf",
    value: runStatusLabel(last.status),
    sub: [when ? formatDateTime(when) : null, last.message].filter(Boolean).join(" · "),
    href: buildRoute("overview", "run", last.id),
    kind: problem ? "error" : null,
    extra: canRetryRun(last.status, status.activeRun) ? retryButton(ctx) : null,
  });
}

/** Wann der Überblick zuletzt aktualisiert wurde, oder warum es nicht geklappt hat. */
function digestKpi(overview) {
  if (!overview) return null;
  const last = overview.lastRun;
  const problem = last && isProblemRunStatus(last.status);
  const sub = problem ? last.message ?? "Letzter Versuch abgebrochen"
    : overview.pending > 0 ? `${formatNumber(overview.pending)} warten auf Einordnung`
      : !overview.enabled ? "Nach Zeitplan abgeschaltet"
        : overview.nextRunAt ? `Nächstes Mal ${formatShortDateTime(overview.nextRunAt)}` : null;
  return kpi({
    label: "Überblick",
    value: problem ? "Nicht aktualisiert" : overview.updatedAt ? formatShortDateTime(overview.updatedAt) : "Noch nie",
    sub, href: buildRoute("digest"), kind: problem ? "error" : null,
  });
}

function usageKpi(usage) {
  if (!usage) return kpi({ label: "Monatsverbrauch", value: "–", href: buildRoute("usage") });
  const percent = (value) => (value === null || value === undefined ? "kein Limit" : formatPercent(value / 100));
  return kpi({
    label: "Monatsverbrauch",
    value: `Claude ${formatUsd(usage.claudeCostUsd)}`,
    sub: `${formatNumber(usage.claudeCalls)} Aufrufe · ElevenLabs ${percent(usage.elevenlabsPercent)} · X ${percent(usage.xPercent)}`,
    href: buildRoute("usage"),
  });
}

function tipsKpi(openTips) {
  const count = openTips ?? 0;
  return kpi({ label: "Offene Tipps", value: formatNumber(count), sub: count > 0 ? "Kommen in den nächsten Lauf" : "Keiner wartet", href: buildRoute("tips") });
}

/**
 * Letzte Folge als eigener Abschnitt: Kopfzeile mit Weg ins Archiv, links Band, Titel, Hook, Eckdaten und der Knopf,
 * rechts dieselbe Kassette wie im Archiv, als 3D-Körper, der sich dem Zeiger zuneigt. Knopf, Titel und Kassette öffnen den
 * Beitrag; die Kassette fliegt dabei von hier ins Deck. Gespielt wird dort.
 */
function latestEpisode(episode) {
  const info = cassetteInfo(episode), href = buildRoute("episodes", episode.id);
  const tape = el("span", { class: "tape" }, el("span", { class: "tape-shadow" }), buildCassette(info));
  dressTape(tape, info); // 3D-Standbild über der SVG-Kassette, sobald das Modell geladen ist
  // Darüber die Kassette als Körper, der sich dem Zeiger zuneigt; ohne WebGL 2 und in der 2D-Ansicht bleibt die SVG-Kassette.
  let show = null;
  loadTape3d().then((tape3d) => {
    show = tape3d?.showpiece?.() ?? null;
    if (!show) return;
    tape.append(show.canvas);
    tape.classList.add("is-live");
    show.rest(true);
    show.set(info);
  });
  const owns = () => show?.canvas.parentNode === tape;
  const lean = (event) => {
    if (!owns() || event.pointerType === "touch") return;
    const r = tape.getBoundingClientRect();
    if (r.width > 0) show.tilt((event.clientX - (r.left + r.width / 2)) / (r.width * 0.8), (event.clientY - (r.top + r.height / 2)) / (r.height * 0.9));
  };
  // Beim Öffnen übernimmt das Archiv die Kassette von ihrem Platz hier und lässt sie ins Deck fliegen.
  const hand = () => {
    if (owns()) show.rest(true);
    const r = tape.getBoundingClientRect();
    handTape(episode.id, { left: r.left, top: r.top, width: r.width, height: r.height });
  };
  const fact = (label, value) => el("div", { class: "latest__fact" }, el("dt", {}, label), el("dd", {}, value));
  return el("section", { class: "latest", "aria-labelledby": "latest-head", onpointermove: lean, onpointerleave: () => { if (owns()) show.rest(); } },
    el("header", { class: "latest__head" },
      el("h2", { class: "latest__label", id: "latest-head" }, "Letzte Folge"),
      el("a", { class: "latest__all", href: buildRoute("episodes") }, "Alle Folgen", sprite("i-arrow", null))),
    el("div", { class: "latest__meta" },
      el("div", { class: "latest__band" }, el("span", {}, `Band ${info.no}`), ...episodeBadges(episode).map(badge)),
      el("h3", { class: "latest__title" }, el("a", { class: "latest__link", href, onclick: hand }, episode.title)),
      episode.hook ? el("p", { class: "latest__hook" }, episode.hook) : null,
      el("dl", { class: "latest__facts" },
        fact("Erschienen", formatDateTime(episode.createdAt)),
        episode.durationSeconds ? fact("Länge", `${formatDuration(episode.durationSeconds)} Min.`) : null,
        fact("Inhalt", topicCountLabel(episode.topicCount))),
      el("a", { class: "button button--solid latest__open", href, onclick: hand }, sprite("i-play", null), "Folge öffnen")),
    // Die Kassette ist derselbe Weg noch einmal als Bild: für Maus, nicht für Tastatur und Vorleser.
    el("a", { class: "latest__tape", href, tabindex: "-1", "aria-hidden": "true", onclick: hand },
      el("span", { class: "well" },
        el("i", { class: "crop tl" }), el("i", { class: "crop tr" }), el("i", { class: "crop bl" }), el("i", { class: "crop br" }),
        tape)));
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
    el("h2", {}, `${run.kind === "OVERVIEW" ? "Überblicks-Lauf" : "Lauf"} ${run.id} – ${runStatusLabel(run.status)}`),
    el("div", { class: "card__meta" },
      el("span", {}, TRIGGER_LABELS[run.trigger] ?? run.trigger),
      el("span", {}, `Beginn ${formatDateTime(run.startedAt)}`),
      run.finishedAt ? el("span", {}, `Ende ${formatDateTime(run.finishedAt)}`) : null,
      run.claudeProfile ? el("span", {}, `Claude-Profil ${run.claudeProfile}`) : null),
    view.kind === "error" ? el("p", { class: "tile__error", role: "alert" }, view.text) : null,
    run.kind !== "OVERVIEW" && canRetryRun(run.status) ? retryButton(ctx) : null,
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
        el("td", {}, stepLabel(s.step)), el("td", {}, stepItem(s)), el("td", {}, stepStatusLabel(s.status)),
        el("td", {}, formatNumber(s.attempts)), el("td", {}, s.error ?? s.detail ?? ""))))));
}

/** Teil eines Schritts: bei Quellen Anbieter-Zeichen und Name, sonst der Schlüssel. */
function stepItem(step) {
  const source = step.source;
  if (step.channel) return `Suchauftrag „${step.channel}“`;
  if (!source) return step.itemKey || "–";
  const mark = sourceMark(source.type);
  const type = typeInfo(source.type).label;
  return el("span", { class: "step-source", title: type },
    mark ? sprite(mark) : null,
    el("span", { class: "visually-hidden" }, `${type}: `),
    runSourceName(source));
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
