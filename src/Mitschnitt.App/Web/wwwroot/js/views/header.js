// Kopfleiste und Statuszeile: Status (nächster Termin / aktiver Schritt / Fehlerhinweis mit Link) und Knopf „Folge jetzt erzeugen“.
import { el, icon, sprite } from "../ui.js";
import { buildRoute } from "../router.js";
import { canStartRun, headerStatus } from "../run-status.js";

const KIND_ICONS = { running: "autorenew", paused: "pause_circle", error: "error_outline", off: "power_settings_new", idle: "schedule" };

/** Zeichnet Status und Aktionen in die vorhandenen Knoten der Kopfzeile. */
export function renderHeader(state, ctx, { statusNode, actionsNode }) {
  const loadable = state.status;
  const status = loadable?.data ?? null;
  let line;
  if (state.notice) {
    line = el("span", { class: `header__line header__line--notice header__line--${state.notice.kind}` }, icon("info"), el("span", {}, state.notice.text));
  } else if (!status && loadable?.status === "error") {
    line = el("span", { class: "header__line header__line--error" }, icon("error_outline"), el("span", {}, "Keine Verbindung zur App"));
  } else if (status) {
    const view = headerStatus(status);
    const children = [icon(KIND_ICONS[view.kind] ?? "schedule"), el("span", {}, view.text)];
    if (view.runId && view.kind !== "idle") {
      children.push(el("a", { class: "header__link", href: buildRoute("overview", "run", view.runId) }, "Details"));
    }
    line = el("span", { class: `header__line header__line--${view.kind}` }, ...children);
  } else {
    line = el("span", { class: "header__line" }, "");
  }
  statusNode.replaceChildren(line);

  // Der Knopf bleibt derselbe Knoten, damit der Tastaturfokus Fortschrittsmeldungen übersteht.
  let button = actionsNode.querySelector("button[data-action=start-run]");
  if (!button) {
    button = el("button", { class: "btn", type: "button", "data-action": "start-run", onclick: () => ctx.actions.startRun() });
    actionsNode.replaceChildren(button);
  }
  button.disabled = !status || !canStartRun(status, state.starting);
  const label = state.starting ? "Lauf startet …" : "Folge jetzt erzeugen";
  button.title = status?.activeRun?.kind === "OVERVIEW" ? "Der Überblick wird gerade aktualisiert" : status?.activeRun ? "Es läuft bereits ein Lauf" : status?.onboardingCompleted === false ? "Erst die Ersteinrichtung abschließen" : label;
  button.setAttribute("aria-label", label);
  button.replaceChildren(el("span", {}, label), sprite("i-arrow", null));
}
