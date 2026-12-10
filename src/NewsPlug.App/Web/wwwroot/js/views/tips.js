// Tipps: Adresse mit optionaler Notiz einreichen; Liste mit Zustand (offen, übernommen mit Folge, abgelehnt mit Grund).
import { el, icon, badge, emptyState, loadingState, errorState } from "../ui.js";
import { formatDateTime } from "../format.js";
import { canDeleteTip, tipStatusBadge } from "../tip-format.js";

const URL_MAX = 2000;
const NOTE_MAX = 500;

export const tipsView = {
  /** Zustandsteile, deren Änderung die Ansicht neu zeichnet. */
  keys: () => ["tips", "tipForm"],

  enter(ctx) {
    ctx.actions.loadTips();
  },

  render(state, ctx) {
    const list = state.tips?.data;
    if (!list) {
      if (state.tips?.status === "error") {
        return errorState(`Tipps nicht verfügbar: ${state.tips.error.message}`, { label: "Erneut versuchen", run: ctx.actions.loadTips });
      }
      return loadingState("Lade Tipps …");
    }
    return el("div", { class: "tips" },
      el("p", { class: "muted" }, "Ein Tipp kommt in den nächsten Lauf. Lässt sich die Seite nicht belastbar auswerten, wird er mit Grund abgelehnt."),
      formBox(state.tipForm ?? {}, ctx),
      el("section", { class: "section" }, el("h3", {}, "Eingereichte Tipps"),
        list.items.length > 0
          ? el("ul", { class: "tip-list" }, list.items.map((item) => row(item, ctx)))
          : emptyState("Noch keine Tipps eingereicht.")));
  },
};

function row(item, ctx) {
  return el("li", { class: "tip-row", "data-tip": item.id },
    el("div", { class: "tip-row__body" },
      el("div", { class: "tip-row__title" }, el("strong", {}, item.url), badge(tipStatusBadge(item))),
      item.note ? el("p", { class: "muted" }, item.note) : null,
      el("p", { class: "muted" }, "Eingereicht ", formatDateTime(item.createdAt),
        item.status === "TAKEN" && item.episodeId ? el("span", {}, " · ", el("a", { href: `#/episodes/${item.episodeId}` }, "Zur Folge")) : null),
      item.status === "REJECTED" && item.reason ? el("p", { class: "tip-row__reason" }, icon("info"), "Grund: ", item.reason) : null),
    canDeleteTip(item)
      ? el("div", { class: "tip-row__actions" },
        el("button", { class: "button button--danger", type: "button", "aria-label": `Tipp ${item.url} löschen`, onclick: () => ctx.actions.deleteTip(item) },
          icon("delete"), "Löschen"))
      : null);
}

/** Formular zum Einreichen; Eingaben liegen im Zustand, damit sie ein Neuzeichnen überstehen. */
function formBox(form, ctx) {
  const draft = form.draft ?? { url: "", note: "" };
  const url = el("input", { id: "tip-url", class: "field__input", type: "url", maxlength: URL_MAX, required: true, value: draft.url, placeholder: "https://…", autocomplete: "off" });
  const note = el("textarea", { id: "tip-note", class: "field__input", rows: 2, maxlength: NOTE_MAX }, draft.note);
  const submit = (event) => {
    event?.preventDefault?.();
    ctx.actions.addTip({ url: url.value, note: note.value });
  };
  return el("form", { class: "section tip-form", novalidate: true, onsubmit: submit, "aria-label": "Tipp einreichen" },
    el("h3", {}, "Tipp einreichen"),
    el("label", { class: "field", for: "tip-url" }, el("span", { class: "field__label" }, "Adresse"), url),
    el("label", { class: "field", for: "tip-note" }, el("span", { class: "field__label" }, "Notiz (optional)"), note),
    form.error ? el("p", { class: "form-error", role: "alert" }, icon("error_outline"), form.error) : null,
    el("div", { class: "detail__actions" },
      el("button", { class: "button", type: "submit", disabled: form.busy === true }, icon("add"), "Einreichen")));
}
