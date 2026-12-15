// Verbrauch: Monat wählbar; ElevenLabs und X als Füllstand gegen das Limit; Claude mit Kennzahlen, Kosten je Lauf und je
// Schritt als Balken und den Läufen zum Aufklappen (Tokens, Websuchen, gemeldete Kosten, Dauer je Schritt).
// Eine Messgröße je Diagramm; den Zustand eines Laufs trägt die Füllung der Säule, nicht die Farbe.
import { el, icon, badge, kpi, cssVars, emptyState, loadingState, errorState } from "../ui.js";
import { buildRoute } from "../router.js";
import { formatDate, formatDateTime, formatElapsed, formatNumber, formatUsd } from "../format.js";
import { runStatusLabel, stepLabel } from "../run-status.js";
import {
  costByStep, costColumns, formatAmount, hasNextMonth, kindLabel, kindRows, meterLevel, meterWidth, monthLabel, percentText, serviceLabel, shiftMonth,
} from "../usage-format.js";

const monthOf = (route) => route.params[0] ?? null;
const costText = (cost) => (cost === null || cost === undefined ? "–" : formatUsd(cost));
const HEAD = ["Schritt", "Aufrufe", "Tokens ein/aus", "Websuchen", "Kosten", "Dauer"];

export const usageView = {
  /** Zustandsteile, deren Änderung die Ansicht neu zeichnet. */
  keys: () => ["usage"],

  enter(ctx, route) {
    ctx.actions.loadUsage(monthOf(route));
  },

  render(state, ctx) {
    const loadable = state.usage;
    const report = loadable?.data;
    if (!report) {
      if (loadable?.status === "error") {
        return errorState(`Verbrauch nicht verfügbar: ${loadable.error.message}`, { label: "Erneut versuchen", run: () => ctx.actions.loadUsage(monthOf(state.route)) });
      }
      return loadingState("Lade Verbrauch …");
    }

    return el("div", { class: "usage" },
      monthPicker(report),
      block("Dienste gegen Monatslimit", el("div", { class: "gauges" }, report.services.map(gauge))),
      claudeBlock(report.claude),
      report.claude.runs?.length ? block(`Läufe im ${monthLabel(report.month)}`, el("div", { class: "run-folds" }, report.claude.runs.map(runFold))) : null);
  },
};

const block = (title, ...children) => el("section", { class: "usage__block" }, el("h3", { class: "usage__title" }, title), ...children);

function monthPicker(report) {
  const previous = shiftMonth(report.month, -1);
  const next = shiftMonth(report.month, 1);
  const canNext = hasNextMonth(report.month, report.currentMonth);
  return el("nav", { class: "month-picker", "aria-label": "Monat wählen" },
    el("a", { class: "button button--secondary", href: buildRoute("usage", previous), title: monthLabel(previous) }, icon("chevron_left"), "Zurück"),
    el("strong", { class: "month-picker__label", "aria-live": "polite" }, monthLabel(report.month)),
    canNext
      ? el("a", { class: "button button--secondary", href: buildRoute("usage", next), title: monthLabel(next) }, "Weiter", icon("chevron_right"))
      : el("span", { class: "button button--secondary button--disabled", "aria-disabled": "true" }, "Weiter", icon("chevron_right")));
}

/** Dienst gegen sein Limit: große Prozentzahl, Füllstand mit Warnmarke, Verbrauchtes und Freies als Text. */
function gauge(service) {
  const level = meterLevel(service);
  const label = serviceLabel(service.service);
  const warnAt = Number.isFinite(service.warnAtPercent) ? service.warnAtPercent : null;
  const free = Math.max(0, (service.limit ?? 0) - (service.used ?? 0));
  return el("section", { class: `gauge gauge--${level}`, "data-service": service.service, "aria-label": `${label}: ${percentText(service.percent)} des Monatslimits` },
    el("div", { class: "gauge__head" },
      el("span", { class: "tile__label" }, label),
      level === "ok" ? null : badge({ label: level === "full" ? "Limit erreicht" : `Warnschwelle ${formatNumber(service.warnAtPercent)} % erreicht`, kind: "warn" })),
    el("div", { class: "gauge__row" },
      el("span", { class: "gauge__num" }, percentText(service.percent)),
      el("div", { class: "gauge__plot" },
        cssVars(el("div", { class: "gauge__track" },
          el("i", { class: "gauge__fill" }),
          warnAt === null ? null : el("i", { class: "gauge__mark" }, el("span", {}, `Warnung ab ${formatNumber(warnAt)} %`))),
        { "--p": (meterWidth(service.percent) / 100).toFixed(4), "--mark": ((warnAt ?? 100) / 100).toFixed(2) }),
        el("div", { class: "gauge__scale" }, el("span", {}, "0"), el("span", {}, formatAmount(service.limit / 2, service.unit)), el("span", {}, formatAmount(service.limit, service.unit))))),
    el("p", { class: "gauge__text" }, el("strong", {}, formatAmount(service.used, service.unit)), ` von ${formatAmount(service.limit, service.unit)} · ${formatAmount(free, service.unit)} frei`));
}

function claudeBlock(claude) {
  if (claude.calls === 0) return block("Claude", emptyState("In diesem Monat gab es keine Claude-Aufrufe."));
  const runs = claude.runs.filter((run) => run.runId !== null && run.runId !== undefined).length;
  const perRun = (text) => (runs > 0 ? text : null);
  const columns = costColumns(claude.runs), steps = costByStep(claude.runs);
  return block("Claude",
    el("div", { class: "kpis kpis--5" },
      kpi({ label: "Kosten", value: costText(claude.reportedCostUsd), sub: "vom Claude-Prozess gemeldet" }),
      kpi({ label: "Aufrufe", value: formatNumber(claude.calls), sub: perRun(`${formatNumber(runs)} ${runs === 1 ? "Lauf" : "Läufe"}`) }),
      kpi({ label: "Tokens ein / aus", value: `${formatNumber(claude.inputTokens)} / ${formatNumber(claude.outputTokens)}`, sub: "Eingabe / Ausgabe" }),
      kpi({ label: "Websuchen", value: formatNumber(claude.webSearches), sub: perRun(`${formatNumber(claude.webSearches / Math.max(1, runs), { decimals: 1 })} je Lauf`) }),
      kpi({ label: "Dauer", value: formatElapsed(claude.durationMs), sub: perRun(`${formatElapsed(claude.durationMs / Math.max(1, runs))} je Lauf`) })),
    kindTable(kindRows(claude.byKind), claude),
    columns.length > 0 && steps.length > 0 ? el("div", { class: "charts" }, columnChart(columns), stepChart(steps)) : null);
}

/** Podcast und Überblick getrennt, darunter beide zusammen. */
function kindTable(rows, claude) {
  if (rows.length === 0) return null;
  const cells = (row) => [formatNumber(row.calls), `${formatNumber(row.inputTokens)} / ${formatNumber(row.outputTokens)}`, formatNumber(row.webSearches), costText(row.reportedCostUsd)];
  return el("table", { class: "table", "data-section": "by-kind" },
    el("thead", {}, el("tr", {}, ["Laufart", "Läufe", "Aufrufe", "Tokens ein/aus", "Websuchen", "Kosten", "Kosten je Lauf"].map((name) => el("th", {}, name)))),
    el("tbody", {}, rows.map((row) => el("tr", {},
      [row.label, row.runs > 0 ? formatNumber(row.runs) : "–", ...cells(row), costText(row.costPerRun)].map((text) => el("td", {}, text))))),
    el("tfoot", {}, el("tr", {},
      ["Zusammen", formatNumber(rows.reduce((sum, row) => sum + row.runs, 0)), ...cells(claude), ""].map((text) => el("th", {}, text)))));
}

/** Kosten je Lauf als Säulen, ältester links. Abgebrochene Läufe sind schraffiert, Flauten nur umrandet. */
function columnChart(columns) {
  const kinds = new Set(columns.map((column) => column.kind));
  const legend = (kind, label) => (kinds.has(kind) ? el("span", {}, el("i", { class: kind === "ok" ? null : `is-${kind}` }), label) : null);
  const dense = columns.length > 14;
  const minor = (column) => (column.runKind === "PODCAST" ? "" : " col--minor");
  return el("figure", { class: "chart" },
    el("figcaption", { class: "chart__head" }, el("span", { class: "label" }, "Kosten je Lauf"), el("span", { class: "muted" }, "in US-Dollar, vom Claude-Prozess gemeldet")),
    el("div", { class: `cols${dense ? " cols--dense" : ""}`, role: "list" }, columns.map((column, i) => {
      const title = [column.runId === null ? "Außerhalb eines Laufs" : `Lauf ${column.runId} (${kindLabel(column.runKind)})`, column.status ? runStatusLabel(column.status) : null,
        column.startedAt ? formatDateTime(column.startedAt) : null, formatUsd(column.cost), `${formatNumber(column.calls)} Aufrufe`].filter(Boolean).join(" · ");
      const attributes = { class: `col${column.kind === "ok" ? "" : ` col--${column.kind}`}${minor(column)}`, role: "listitem", title };
      const content = [el("span", { class: "col__val" }, formatNumber(column.cost, { decimals: 2 })), el("span", { class: "col__bar" })];
      const node = column.runId === null ? el("span", attributes, content) : el("a", { ...attributes, href: buildRoute("overview", "run", column.runId) }, content);
      return cssVars(node, { "--v": column.share.toFixed(4), "--i": i });
    })),
    el("div", { class: `cols-x${dense ? " cols-x--dense" : ""}`, "aria-hidden": "true" }, columns.map((column) =>
      el("span", { class: minor(column).trim() || null }, el("b", {}, column.runId === null ? "–" : String(column.runId)), el("small", {}, column.startedAt ? formatDate(column.startedAt).replace(/^\D+/, "").slice(0, 6) : "")))),
    el("p", { class: "legend" }, legend("ok", "abgeschlossen"), legend("failed", "abgebrochen"), legend("nothing", "Flaute")));
}

/** Kosten je Schritt über alle Läufe des Monats; der größte Posten trägt Orange. */
function stepChart(steps) {
  return el("figure", { class: "chart" },
    el("figcaption", { class: "chart__head" }, el("span", { class: "label" }, "Kosten je Schritt"), el("span", { class: "muted" }, "Anteil am Monat")),
    el("div", { class: "hbars" }, steps.map((step, i) => el("div", { class: `hbar${i === 0 ? " hbar--top" : ""}` },
      el("span", { class: "hbar__name" }, stepLabel(step.step)),
      cssVars(el("span", { class: "hbar__track" }, el("i", { class: "hbar__fill" })), { "--v": step.share.toFixed(4), "--i": i }),
      el("span", { class: "hbar__val" }, formatUsd(step.cost), el("small", {}, `${formatNumber(step.percent)} %`))))));
}

/** Ein Lauf zum Aufklappen: in der Zeile die Summen, darunter die Tabelle je Schritt. */
function runFold(run) {
  const outside = run.runId === null || run.runId === undefined;
  const statusKind = run.status === "FAILED" || run.status === "BLOCKED" ? "warn" : "muted";
  return el("details", { class: "run-fold" },
    el("summary", {},
      el("span", { class: "run-fold__id" }, outside ? "Außerhalb eines Laufs" : `Lauf ${run.runId} · ${kindLabel(run.kind)}`),
      run.status ? badge({ label: runStatusLabel(run.status), kind: statusKind }) : el("span", { class: "run-fold__gap" }),
      el("span", { class: "run-fold__when" }, run.startedAt ? formatDateTime(run.startedAt) : ""),
      el("span", { class: "run-fold__num" }, `${formatNumber(run.calls)} Aufrufe`),
      el("span", { class: "run-fold__num" }, formatElapsed(run.durationMs)),
      el("span", { class: "run-fold__num run-fold__cost" }, costText(run.reportedCostUsd))),
    el("div", { class: "run-fold__body" },
      el("table", { class: "table" },
        el("thead", {}, el("tr", {}, HEAD.map((name) => el("th", {}, name)))),
        el("tbody", {}, run.steps.map(stepRow)),
        el("tfoot", {}, el("tr", {},
          el("th", {}, "Summe"), el("th", {}, formatNumber(run.calls)), el("th", {}, `${formatNumber(run.inputTokens)} / ${formatNumber(run.outputTokens)}`),
          el("th", {}, formatNumber(run.webSearches)), el("th", {}, costText(run.reportedCostUsd)), el("th", {}, formatElapsed(run.durationMs))))),
      outside ? null : el("a", { href: buildRoute("overview", "run", run.runId) }, `Lauf ${run.runId} ansehen`)));
}

function stepRow(step) {
  return el("tr", {},
    el("td", {}, stepLabel(step.step)), el("td", {}, formatNumber(step.calls)),
    el("td", {}, `${formatNumber(step.inputTokens)} / ${formatNumber(step.outputTokens)}`), el("td", {}, formatNumber(step.webSearches)),
    el("td", {}, costText(step.reportedCostUsd)), el("td", {}, formatElapsed(step.durationMs)));
}
