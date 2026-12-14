// Themen: Kacheln je Themenbereich an/aus, Wichtigkeit je Bereich, Quellenvorschläge je Bereich übernehmen, Gewicht als Anzeige; eigene Themen anlegen und bearbeiten im Dialog, löschen in der Liste.
import { el, icon, badge, sprite, pageBar, emptyState, loadingState, errorState } from "../ui.js";
import { dialogField, openDialog } from "../dialog.js";
import { segment } from "../controls.js";
import {
  AREA_PRIORITIES, areaName, groupByArea, priorityHint, selectionLabel, splitInterests, suggestLabel, weightLabel,
} from "../interest-format.js";
import { openClaudeSuggestDialog } from "./claude-suggest.js";

const NAME_MAX = 80;
const DESCRIPTION_MAX = 300;

export const interestsView = {
  /** Zustandsteile, deren Änderung die Ansicht neu zeichnet. */
  keys: () => ["interests"],

  enter(ctx) {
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
    const groups = groupByArea(list);
    const add = () => openInterestDialog(ctx, null, list);
    return el("div", { class: "interests" },
      pageBar("Die Wichtigkeit eines Bereichs legst du fest; das Gewicht eines Themas ändert sich mit deinen 👍/👎 nach den Folgen.",
        [selectionLabel(list), `${own.length} ${own.length === 1 ? "eigenes" : "eigene"}`],
        el("button", { class: "button", type: "button", "data-action": "interest-add", onclick: add }, icon("add"), "Eigenes Thema")),
      groups.length > 0
        ? groups.map((group) => areaSection(group, ctx))
        : el("section", { class: "section" }, el("h3", {}, "Themenkacheln"),
          tiles.length > 0
            ? el("div", { class: "interest-tiles" }, tiles.map((item) => tile(item, ctx)))
            : el("p", { class: "muted" }, "Keine vorgegebenen Themen vorhanden.")),
      el("section", { class: "section" }, el("h3", {}, "Eigene Themen"),
        own.length > 0
          ? el("ul", { class: "interest-list" }, own.map((item) => ownRow(item, ctx, list)))
          : emptyState("Noch keine eigenen Themen – lege eins an.", { label: "Eigenes Thema", run: add })));
  },
};

/** Ein Themenbereich: Kopf mit Beschreibung, Auswahlstand und Übernahme der Quellenvorschläge, darunter seine Kacheln. */
function areaSection(group, ctx) {
  const label = suggestLabel(group);
  const complete = Number(group.suggestMissing ?? 0) <= 0;
  return el("section", { class: "section interest-area", "data-area": group.key ?? "" },
    el("div", { class: "interest-area__head" },
      el("div", { class: "interest-area__text" },
        el("h3", {}, group.name, el("span", { class: "muted" }, ` · ${group.selected} von ${group.tiles.length}`)),
        group.description ? el("p", { class: "muted" }, group.description) : null,
        group.key ? priorityControl(group, ctx) : null),
      label === null ? null : el("button", {
        class: "button button--secondary", type: "button", disabled: complete, "data-area-suggest": group.key,
        title: complete ? "Alle vorgeschlagenen Quellen zu deinen Themen in diesem Bereich sind eingetragen."
          : "Trägt die vorgeschlagenen Quellen zu deinen gewählten Themen in diesem Bereich unter Quellen ein. Einzeln auswählen kannst du sie unter Quellen › Vorschläge.",
        onclick: () => ctx.actions.adoptAreaSuggestions(group),
      }, icon(complete ? "check" : "playlist_add"), label)),
    group.tiles.length > 0
      ? el("div", { class: "interest-tiles" }, group.tiles.map((item) => tile(item, ctx)))
      : el("p", { class: "muted" }, "Keine vorgegebenen Themen in diesem Bereich."));
}

/** Wichtigkeit des Bereichs: weniger, normal, wichtig. */
function priorityControl(group, ctx) {
  const value = group.priority ?? "NORMAL";
  return el("div", { class: "interest-area__priority", "data-area-priority": group.key, title: priorityHint(value) },
    el("span", { class: "muted" }, "Wichtigkeit"),
    segment({
      value, options: AREA_PRIORITIES, small: true, ariaLabel: `Wichtigkeit von ${group.name}`,
      onChange: (priority) => ctx.actions.setAreaPriority(group, priority),
    }));
}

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
    el("span", { class: "interest-tile__head" },
      el("span", { class: "interest-tile__mark", "aria-hidden": "true" }, sprite("i-check", null)),
      el("span", { class: "interest-tile__name" }, item.name)),
    item.description ? el("span", { class: "interest-tile__text muted" }, item.description) : null,
    weightBar(item));
}

function ownRow(item, ctx, list) {
  const area = areaName(list, item.area);
  return el("li", { class: "interest-row" },
    toggleButton(item, ctx, `interest-row__toggle${item.selected ? " interest-row__toggle--on" : ""}`),
    el("div", { class: "interest-row__body" },
      el("div", { class: "interest-row__title" }, el("strong", {}, item.name),
        area ? badge({ label: area, kind: "accent" }) : null, item.selected ? null : badge({ label: "Aus", kind: "muted" })),
      item.description ? el("p", { class: "muted" }, item.description) : null,
      weightBar(item)),
    el("div", { class: "interest-row__actions" },
      el("button", {
        class: "button button--secondary", type: "button", "aria-label": `Quellen zu ${item.name} von Claude vorschlagen lassen`,
        "data-interest-claude": item.id, title: "Quellen zu diesem Thema von Claude vorschlagen lassen",
        onclick: () => openClaudeSuggestDialog(ctx, { interest: item, returnFocus: `[data-interest-claude="${item.id}"]` }),
      }, icon("auto_awesome"), "Quellen vorschlagen"),
      el("button", {
        class: "button button--secondary", type: "button", "aria-label": `${item.name} bearbeiten`, "data-interest-edit": item.id,
        onclick: () => openInterestDialog(ctx, item, list),
      }, icon("edit"), "Bearbeiten"),
      el("button", { class: "button button--danger", type: "button", "aria-label": `${item.name} löschen`, onclick: () => ctx.actions.deleteInterest(item) },
        icon("delete"), "Löschen")));
}

/** Dialog zum Anlegen (item null) oder Bearbeiten eines eigenen Themas. */
function openInterestDialog(ctx, item, list) {
  const areas = Array.isArray(list?.areas) ? list.areas : [];
  const area = el("select", { id: "interest-area", class: "field__input", name: "area" },
    el("option", { value: "" }, "Ohne Bereich"),
    areas.map((entry) => el("option", { value: entry.key, selected: entry.key === item?.area }, entry.name)));
  const name = el("input", { id: "interest-name", class: "field__input", type: "text", maxlength: NAME_MAX, value: item?.name ?? "", autocomplete: "off" });
  const description = el("textarea", { id: "interest-description", class: "field__input", rows: 3, maxlength: DESCRIPTION_MAX }, item?.description ?? "");
  return openDialog({
    title: item ? "Thema bearbeiten" : "Eigenes Thema anlegen",
    intro: item ? null : "Ein eigenes Thema ist Freitext. Es zählt bei der Auswahl wie eine Kachel und startet mit Gewicht 1,0.",
    body: [
      dialogField("interest-name", "Name", name),
      areas.length > 0 ? dialogField("interest-area", "Themenbereich (bestimmt den Blickwinkel der Folge)", area) : null,
      dialogField("interest-description", "Beschreibung (optional)", description),
    ],
    submitIcon: "check", submitLabel: "Speichern", focus: name,
    returnFocus: item ? `[data-interest-edit="${item.id}"]` : "[data-action=interest-add]",
    onSubmit: () => (String(name.value ?? "").trim() === "" ? "Bitte einen Namen angeben."
      : ctx.actions.saveInterest({
        id: item?.id ?? null, name: name.value, description: description.value,
        ...(areas.length > 0 ? { area: area.value || null } : {}),
      })),
  });
}
