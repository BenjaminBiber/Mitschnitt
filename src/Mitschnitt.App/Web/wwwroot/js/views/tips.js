// Tipps: eingereichte Adressen als Kacheln mit Zustand (offen, übernommen mit Folge, abgelehnt mit Grund); Einreichen im Dialog.
import { el, icon, badge, sprite, pageBar, emptyState, loadingState, errorState } from "../ui.js";
import { dialogField, openDialog } from "../dialog.js";
import { buildRoute } from "../router.js";
import { formatDateTime } from "../format.js";
import { canDeleteTip, tipCounts, tipParts, tipStatusBadge, tipUrlError } from "../tip-format.js";

const URL_MAX = 2000;
const NOTE_MAX = 500;

export const tipsView = {
  /** Zustandsteile, deren Änderung die Ansicht neu zeichnet. */
  keys: () => ["tips"],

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
    const open = () => openTipDialog(ctx);
    return el("div", { class: "tips" },
      pageBar("Ein Tipp kommt in den nächsten Lauf. Lässt sich die Seite nicht belastbar auswerten, wird er mit Grund abgelehnt.", tipCounts(list.items),
        el("button", { class: "button", type: "button", "data-action": "tip-add", onclick: open }, icon("add"), "Tipp einreichen")),
      list.items.length > 0
        ? el("div", { class: "tip-cards" }, list.items.map((item) => card(item, ctx)))
        : emptyState("Noch keine Tipps eingereicht.", { label: "Tipp einreichen", run: open }));
  },
};

function card(item, ctx) {
  const { host, path } = tipParts(item.url);
  return el("article", { class: `card tip-card tip-card--${String(item.status ?? "open").toLowerCase()}`, "data-tip": item.id },
    el("div", { class: "card__body" },
      el("div", { class: "card__meta" }, badge(tipStatusBadge(item)), el("span", {}, formatDateTime(item.createdAt))),
      el("h2", { class: "tip-card__host", title: item.url }, host),
      path ? el("p", { class: "tip-card__path" }, path) : null,
      item.note ? el("p", { class: "tip-card__note" }, item.note) : null,
      item.status === "REJECTED" && item.reason ? el("p", { class: "tip-row__reason" }, icon("info"), el("span", {}, "Grund: ", item.reason)) : null),
    el("footer", { class: "card__foot" }, foot(item, ctx)));
}

function foot(item, ctx) {
  if (canDeleteTip(item)) {
    return [
      el("span", { class: "muted" }, "Kommt in den nächsten Lauf"),
      el("button", { class: "button button--danger", type: "button", "aria-label": `Tipp ${item.url} löschen`, onclick: () => ctx.actions.deleteTip(item) },
        icon("delete"), "Löschen"),
    ];
  }
  if (item.status === "TAKEN" && item.episodeId) {
    return [
      el("span", { class: "muted" }, "In einer Folge"),
      el("a", { class: "button", href: buildRoute("episodes", item.episodeId) }, "Zur Folge", sprite("i-arrow", null)),
    ];
  }
  return el("span", { class: "muted" }, item.status === "TAKEN" ? "Übernommen" : "Nicht übernommen");
}

/** Dialog „Tipp einreichen“; die Adresse wird schon hier geprüft, maßgeblich bleibt der Host. */
function openTipDialog(ctx) {
  const url = el("input", { id: "tip-url", class: "field__input", type: "url", maxlength: URL_MAX, placeholder: "https://…", autocomplete: "off" });
  const note = el("textarea", { id: "tip-note", class: "field__input", rows: 3, maxlength: NOTE_MAX });
  return openDialog({
    area: "Tipps", title: "Tipp einreichen",
    intro: "Die Adresse kommt in den nächsten Lauf. Die Notiz hilft bei der Einordnung.",
    body: [dialogField("tip-url", "Adresse", url), dialogField("tip-note", "Notiz (optional)", note)],
    submitIcon: "add", submitLabel: "Einreichen", focus: url, returnFocus: "[data-action=tip-add]",
    onSubmit: () => tipUrlError(url.value) ?? ctx.actions.addTip({ url: url.value, note: note.value }),
  });
}
