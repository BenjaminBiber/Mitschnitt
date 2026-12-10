// Verbrauch: Monat wählbar; Claude je Lauf/Schritt (Tokens, Websuchen, gemeldete Kosten, Dauer), ElevenLabs und X gegen Limit.
import { el, icon, badge, emptyState, loadingState, errorState } from "../ui.js";
import { buildRoute } from "../router.js";
import { formatDateTime, formatElapsed, formatNumber, formatUsd } from "../format.js";
import { runStatusLabel, stepLabel } from "../run-status.js";
import { formatAmount, hasNextMonth, meterLevel, meterWidth, monthLabel, percentText, serviceLabel, shiftMonth } from "../usage-format.js";

const monthOf = (route) => route.params[0] ?? null;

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
      el("div", { class: "tiles" }, report.services.map(serviceTile)),
      claudeSection(report.claude));
  },
};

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

function serviceTile(service) {
  const level = meterLevel(service);
  const label = serviceLabel(service.service);
  return el("section", { class: `tile tile--usage tile--${level}`, "data-service": service.service },
    el("span", { class: "tile__label" }, label),
    el("span", { class: "tile__value" }, percentText(service.percent)),
    // <progress> statt Inline-Stil: die Content-Security-Policy erlaubt keine style-Attribute.
    el("progress", { class: `meter meter--${level}`, value: meterWidth(service.percent), max: 100, "aria-label": `${label}: Monatslimit` }),
    el("span", { class: "muted" }, `${formatAmount(service.used, service.unit)} von ${formatAmount(service.limit, service.unit)}`),
    level === "ok" ? null : badge({
      label: level === "full" ? "Limit erreicht" : `Warnschwelle ${formatNumber(service.warnAtPercent)} % erreicht`,
      kind: "warn",
    }));
}

function claudeSection(claude) {
  if (claude.calls === 0) {
    return el("section", { class: "section" }, el("h3", {}, "Claude"), emptyState("In diesem Monat gab es keine Claude-Aufrufe."));
  }
  return el("section", { class: "section" },
    el("h3", {}, "Claude"),
    el("div", { class: "card__meta" },
      el("span", {}, `${formatNumber(claude.calls)} Aufrufe`),
      el("span", {}, `Tokens ein/aus ${formatNumber(claude.inputTokens)} / ${formatNumber(claude.outputTokens)}`),
      el("span", {}, `${formatNumber(claude.webSearches)} Websuchen`),
      el("span", {}, `Kosten ${costText(claude.reportedCostUsd)}`),
      el("span", {}, `Dauer ${formatElapsed(claude.durationMs)}`)),
    ...claude.runs.map(runBlock));
}

function runBlock(run) {
  const title = run.runId === null || run.runId === undefined
    ? el("span", {}, "Außerhalb eines Laufs")
    : el("a", { href: buildRoute("overview", "run", run.runId) }, `Lauf ${run.runId}`);
  return el("div", { class: "usage-run" },
    el("h4", {}, title,
      run.status ? el("span", { class: "muted" }, runStatusLabel(run.status)) : null,
      run.startedAt ? el("span", { class: "muted" }, formatDateTime(run.startedAt)) : null),
    el("table", { class: "table" },
      el("thead", {}, el("tr", {}, ["Schritt", "Aufrufe", "Tokens ein/aus", "Websuchen", "Kosten", "Dauer"].map((name) => el("th", {}, name)))),
      el("tbody", {}, run.steps.map(stepRow)),
      el("tfoot", {}, el("tr", {},
        el("th", {}, "Summe"), el("th", {}, formatNumber(run.calls)), el("th", {}, `${formatNumber(run.inputTokens)} / ${formatNumber(run.outputTokens)}`),
        el("th", {}, formatNumber(run.webSearches)), el("th", {}, costText(run.reportedCostUsd)), el("th", {}, formatElapsed(run.durationMs))))));
}

function stepRow(step) {
  return el("tr", {},
    el("td", {}, stepLabel(step.step)), el("td", {}, formatNumber(step.calls)),
    el("td", {}, `${formatNumber(step.inputTokens)} / ${formatNumber(step.outputTokens)}`), el("td", {}, formatNumber(step.webSearches)),
    el("td", {}, costText(step.reportedCostUsd)), el("td", {}, formatElapsed(step.durationMs)));
}

const costText = (cost) => (cost === null || cost === undefined ? "–" : formatUsd(cost));
