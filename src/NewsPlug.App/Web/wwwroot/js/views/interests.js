// Themen: Kacheln an/aus, eigene Themen anlegen, bearbeiten und löschen, Gewicht als Anzeige.
import { el, icon, badge, emptyState, loadingState, errorState } from "../ui.js";
import { selectionLabel, splitInterests, weightLabel } from "../interest-format.js";

const NAME_MAX = 80;
const DESCRIPTION_MAX = 300;

export const interestsView = {
  /** Zustandsteile, deren Änderung die Ansicht neu zeichnet. */
  keys: () => ["interests", "interestForm"],

  enter(ctx) {
    ctx.actions.closeInterestForm();
    ctx.actions.loadInterests();
  },

  render(state, ctx) {
    const list = state.interests?.data;
    if (!list) {
      if (state.interests?.status === "error") {
        return errorState(`Themen nicht verfügbar: ${state.interests.error.message}`, { label: "Erneut versuchen", run: ctx.actions.loadInterests });
      }
      return loadingState("Lade Themen …");
    }
    const { tiles, own } = splitInterests(list);
    const form = state.interestForm;
    return el("div", { class: "interests" },
      el("div", { class: "interests__bar" },
        el("p", { class: "muted" }, selectionLabel(list), " · Das Gewicht zeigt, wie stark ein Thema bei der Auswahl zählt; es ändert sich mit deinen 👍/👎 nach den Folgen."),
        el("button", { class: "button", type: "button", disabled: form?.id === null, onclick: () => ctx.actions.openInterestForm(null) },
          icon("add"), "Eigenes Thema")),
      form ? formBox(form, ctx) : null,
      el("section", { class: "section" }, el("h3", {}, "Themenkacheln"),
        tiles.length > 0
          ? el("div", { class: "interest-tiles" }, tiles.map((item) => tile(item, ctx)))
          : el("p", { class: "muted" }, "Keine vorgegebenen Themen vorhanden.")),
      el("section", { class: "section" }, el("h3", {}, "Eigene Themen"),
        own.length > 0
          ? el("ul", { class: "interest-list" }, own.map((item) => ownRow(item, form, ctx)))
          : emptyState("Noch keine eigenen Themen – lege eins an.", { label: "Eigenes Thema", run: () => ctx.actions.openInterestForm(null) })));
  },
};

/** Schalter an/aus; nach der Änderung bekommt er den Fokus zurück, weil die Ansicht neu gezeichnet wird. */
function toggleButton(item, ctx, className, ...children) {
  const next = !item.selected;
  return el("button", {
    class: className,
    type: "button",
    role: "switch",
    "aria-checked": item.selected ? "true" : "false",
    "aria-label": children.length === 0 ? item.name : null,
    "data-interest-toggle": item.id,
    title: item.selected ? "Thema abwählen" : "Thema auswählen",
    onclick: () => ctx.actions.toggleInterest(item, next)?.then?.(() => document.querySelector?.(`[data-interest-toggle="${item.id}"]`)?.focus?.()),
  }, ...children);
}

function weightBar(item) {
  return el("span", { class: "weight", title: `Gewicht ${weightLabel(item.weight)} (Spanne 0,2–2,0)` },
    el("meter", { class: "weight__bar", min: 0.2, max: 2, value: item.weight, "aria-hidden": "true" }),
    el("span", { class: "weight__value" }, "Gewicht ", weightLabel(item.weight)));
}

function tile(item, ctx) {
  return toggleButton(item, ctx, `interest-tile${item.selected ? " interest-tile--on" : ""}`,
    el("span", { class: "interest-tile__head" }, icon(item.selected ? "check_circle" : "radio_button_unchecked"),
      el("span", { class: "interest-tile__name" }, item.name)),
    item.description ? el("span", { class: "interest-tile__text muted" }, item.description) : null,
    weightBar(item));
}

function ownRow(item, form, ctx) {
  const editing = form?.id === item.id;
  return el("li", { class: `interest-row${editing ? " interest-row--editing" : ""}` },
    toggleButton(item, ctx, `interest-row__toggle${item.selected ? " interest-row__toggle--on" : ""}`),
    el("div", { class: "interest-row__body" },
      el("div", { class: "interest-row__title" }, el("strong", {}, item.name), item.selected ? null : badge({ label: "Aus", kind: "muted" })),
      item.description ? el("p", { class: "muted" }, item.description) : null,
      weightBar(item)),
    el("div", { class: "interest-row__actions" },
      el("button", { class: "button button--secondary", type: "button", "aria-label": `${item.name} bearbeiten`, onclick: () => ctx.actions.openInterestForm(item.id) },
        icon("edit"), "Bearbeiten"),
      el("button", { class: "button button--danger", type: "button", "aria-label": `${item.name} löschen`, onclick: () => ctx.actions.deleteInterest(item) },
        icon("delete"), "Löschen")));
}

/** Formular zum Anlegen (id null) oder Bearbeiten; die Eingaben liegen im Zustand, damit sie ein Neuzeichnen überstehen. */
function formBox(form, ctx) {
  const draft = form.draft ?? { name: "", description: "" };
  const name = el("input", { id: "interest-name", class: "field__input", type: "text", maxlength: NAME_MAX, required: true, value: draft.name, autocomplete: "off" });
  const description = el("textarea", { id: "interest-description", class: "field__input", rows: 2, maxlength: DESCRIPTION_MAX }, draft.description);
  queueMicrotask(() => name.focus?.());

  const submit = (event) => {
    event?.preventDefault?.();
    ctx.actions.saveInterest({ id: form.id, name: name.value, description: description.value });
  };
  return el("form", { class: "section interest-form", novalidate: true, onsubmit: submit, "aria-label": form.id === null ? "Eigenes Thema anlegen" : "Thema bearbeiten" },
    el("h3", {}, form.id === null ? "Eigenes Thema anlegen" : "Thema bearbeiten"),
    el("label", { class: "field", for: "interest-name" }, el("span", { class: "field__label" }, "Name"), name),
    el("label", { class: "field", for: "interest-description" }, el("span", { class: "field__label" }, "Beschreibung (optional)"), description),
    form.error ? el("p", { class: "form-error", role: "alert" }, icon("error_outline"), form.error) : null,
    el("div", { class: "detail__actions" },
      el("button", { class: "button", type: "submit", disabled: form.busy === true }, icon("check"), "Speichern"),
      el("button", { class: "button button--secondary", type: "button", onclick: ctx.actions.closeInterestForm }, "Abbrechen")));
}
