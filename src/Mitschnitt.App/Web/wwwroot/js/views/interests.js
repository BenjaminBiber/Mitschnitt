// Themen: je Themenkanal ein Abschnitt mit Blickwinkel, Wichtigkeit, Kacheln und eigenen Themen (den Stichworten des Kanals).
// Kanäle anlegen (frei oder aus einer Vorlage), bearbeiten, pausieren und löschen; Quellenvorschläge je Kanal übernehmen.
// In der Ersteinrichtung (setup) stehen nur Auswahl, eigene Themen und „Kanal anlegen“.
import { el, icon, badge, sprite, pageBar, emptyState, loadingState, errorState } from "../ui.js";
import { dialogField, openDialog } from "../dialog.js";
import { segment } from "../controls.js";
import { CHANNEL_PRIORITIES, groupByChannel, priorityHint, selectionLabel, suggestLabel, weightLabel } from "../interest-format.js";
import { openChannelDialog } from "./channel-dialog.js";
import { openClaudeSuggestDialog } from "./claude-suggest.js";
import { openChannelSourcesDialog } from "./source-channels.js";

const NAME_MAX = 80;
const DESCRIPTION_MAX = 300;

export const interestsView = {
  /** Zustandsteile, deren Änderung die Ansicht neu zeichnet. */
  keys: () => ["interests"],

  enter(ctx) {
    ctx.actions.loadInterests();
  },

  render(state, ctx, { setup = false } = {}) {
    const list = state.interests?.data;
    if (!list) {
      if (state.interests?.status === "error") {
        return errorState(`Themen nicht verfügbar: ${state.interests.error.message}`, { label: "Erneut versuchen", run: ctx.actions.loadInterests });
      }
      return loadingState("Lade Themen …");
    }
    const groups = groupByChannel(list);
    const add = () => openChannelDialog(ctx, null);
    return el("div", { class: "interests" },
      pageBar("Ein Kanal ist ein Gebiet, das du verfolgst. Sein Blickwinkel und seine Themen entscheiden, was zählt; das Gewicht eines Themas ändert sich mit deinen 👍/👎.",
        [`${groups.length} ${groups.length === 1 ? "Kanal" : "Kanäle"}`, selectionLabel(list)],
        el("button", { class: "button", type: "button", "data-action": "channel-add", onclick: add }, icon("add"), "Kanal anlegen")),
      groups.length > 0
        ? groups.map((group) => channelSection(group, ctx, list, setup))
        : emptyState("Noch kein Kanal – lege einen an, frei oder aus einer Vorlage.", { label: "Kanal anlegen", run: add }));
  },
};

/** Ein Kanal: Kopf mit Auswahlstand, Blickwinkel und Wichtigkeit, rechts die Aktionen, darunter Kacheln und eigene Themen. */
function channelSection(group, ctx, list, setup) {
  return el("section", { class: `section channel${!setup && !group.active ? " channel--paused" : ""}`, "data-channel": group.id },
    el("div", { class: "channel__head" },
      el("div", { class: "channel__text" },
        el("h3", {}, group.name, el("span", { class: "muted" }, ` · ${group.selected} von ${group.tiles.length + group.own.length}`),
          !setup && !group.active ? badge({ label: "Pausiert", kind: "muted" }) : null,
          !setup && group.unsupplied ? badge({ label: "Unversorgt", kind: "warn" }) : null),
        group.perspective
          ? el("p", { class: "muted channel__perspective" }, group.perspective)
          : el("p", { class: "muted" }, "Ohne Blickwinkel zählt nur der allgemeine Neuigkeitswert. Ein Satz dazu, was dir wichtig ist, verbessert die Auswahl."),
        !setup && group.unsupplied
          ? el("p", { class: "channel__hint" }, "Keine Quelle liefert für diesen Kanal. Lass dir Quellen vorschlagen, ordne welche unter „Quellen“ zu oder schalte unter „Bearbeiten“ den Suchauftrag ein.")
          : null,
        priorityControl(group, ctx)),
      el("div", { class: "channel__actions" },
        adoptButton(group, ctx),
        el("button", {
          class: "button button--secondary", type: "button", "data-interest-add": group.id, onclick: () => openInterestDialog(ctx, null, list, group),
        }, icon("add"), "Eigenes Thema"),
        setup ? null : manageButtons(group, ctx))),
    group.tiles.length > 0 ? el("div", { class: "interest-tiles" }, group.tiles.map((item) => tile(item, ctx))) : null,
    group.own.length > 0 ? el("ul", { class: "interest-list" }, group.own.map((item) => ownRow(item, ctx, list, group))) : null,
    group.tiles.length + group.own.length === 0
      ? el("p", { class: "muted" }, "Noch keine Themen. Eigene Themen schärfen die Auswahl und lernen aus deinen Bewertungen.")
      : null);
}

/** „Alle Vorschläge für meine Themen übernehmen“; fehlt, wenn der Katalog zu den gewählten Themen nichts kennt. */
function adoptButton(group, ctx) {
  const label = suggestLabel(group);
  if (label === null) return null;
  const complete = Number(group.suggestMissing ?? 0) <= 0;
  return el("button", {
    class: "button button--secondary", type: "button", disabled: complete, "data-channel-suggest": group.id,
    title: complete ? "Alle vorgeschlagenen Quellen zu deinen Themen in diesem Kanal sind eingetragen."
      : "Trägt die vorgeschlagenen Quellen zu deinen gewählten Themen ein und ordnet sie diesem Kanal zu. Einzeln auswählen kannst du sie unter Quellen › Vorschläge.",
    onclick: () => ctx.actions.adoptChannelSuggestions(group),
  }, icon(complete ? "check" : "playlist_add"), label);
}

function manageButtons(group, ctx) {
  return [
    el("button", {
      class: "button button--secondary", type: "button", "data-channel-claude": group.id, "aria-label": `Quellen für ${group.name} von Claude vorschlagen lassen`,
      title: "Quellen zu diesem Kanal von Claude vorschlagen lassen",
      onclick: () => openClaudeSuggestDialog(ctx, { channel: group, returnFocus: `[data-channel-claude="${group.id}"]` }),
    }, icon("auto_awesome"), "Quellen vorschlagen"),
    el("button", {
      class: "button button--secondary", type: "button", "data-channel-edit": group.id, "aria-label": `Kanal ${group.name} bearbeiten`,
      onclick: () => openChannelDialog(ctx, group),
    }, icon("edit"), "Bearbeiten"),
    el("button", {
      class: "button button--secondary", type: "button", "data-channel-sources": group.id, "aria-label": `Quellen für ${group.name} zuordnen`,
      onclick: () => openChannelSourcesDialog(ctx, group, `[data-channel-sources="${group.id}"]`),
    }, icon("link"), "Quellen zuordnen"),
    el("button", {
      class: "button button--secondary", type: "button", "data-channel-active": group.id, "aria-label": `Kanal ${group.name} ${group.active ? "pausieren" : "fortsetzen"}`,
      title: group.active ? "Läufe sammeln und bewerten nichts für diesen Kanal, bis du ihn fortsetzt." : "Der nächste Lauf berücksichtigt den Kanal wieder.",
      onclick: () => ctx.actions.setChannelActive(group, !group.active),
    }, icon(group.active ? "pause" : "play_arrow"), group.active ? "Pausieren" : "Fortsetzen"),
    el("button", {
      class: "button button--danger", type: "button", "data-channel-delete": group.id, "aria-label": `Kanal ${group.name} löschen`,
      onclick: () => ctx.actions.deleteChannel(group),
    }, icon("delete"), "Löschen"),
  ];
}

/** Wichtigkeit des Kanals: weniger, normal, wichtig. */
function priorityControl(group, ctx) {
  const value = group.priority ?? "NORMAL";
  return el("div", { class: "channel__priority", "data-channel-priority": group.id, title: priorityHint(value) },
    el("span", { class: "muted" }, "Wichtigkeit"),
    segment({
      value, options: CHANNEL_PRIORITIES, small: true, ariaLabel: `Wichtigkeit von ${group.name}`,
      onChange: (priority) => ctx.actions.setChannelPriority(group, priority),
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

function ownRow(item, ctx, list, channel) {
  return el("li", { class: "interest-row" },
    toggleButton(item, ctx, `interest-row__toggle${item.selected ? " interest-row__toggle--on" : ""}`),
    el("div", { class: "interest-row__body" },
      el("div", { class: "interest-row__title" }, el("strong", {}, item.name), item.selected ? null : badge({ label: "Aus", kind: "muted" })),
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
        onclick: () => openInterestDialog(ctx, item, list, channel),
      }, icon("edit"), "Bearbeiten"),
      el("button", { class: "button button--danger", type: "button", "aria-label": `${item.name} löschen`, onclick: () => ctx.actions.deleteInterest(item) },
        icon("delete"), "Löschen")));
}

/** Dialog zum Anlegen (item null) im Kanal oder zum Bearbeiten und Umhängen eines eigenen Themas. */
function openInterestDialog(ctx, item, list, channel) {
  const target = el("select", { id: "interest-channel", class: "field__input", name: "channel" },
    list.channels.map((entry) => el("option", { value: String(entry.id), selected: entry.id === channel.id }, entry.name)));
  const name = el("input", { id: "interest-name", class: "field__input", type: "text", maxlength: NAME_MAX, value: item?.name ?? "", autocomplete: "off" });
  const description = el("textarea", { id: "interest-description", class: "field__input", rows: 3, maxlength: DESCRIPTION_MAX }, item?.description ?? "");
  return openDialog({
    title: item ? "Thema bearbeiten" : "Eigenes Thema anlegen",
    intro: item ? null : "Ein eigenes Thema ist Freitext. Es zählt bei der Auswahl wie eine Kachel und startet mit Gewicht 1,0.",
    body: [
      dialogField("interest-name", "Name", name),
      dialogField("interest-channel", "Kanal", target),
      dialogField("interest-description", "Beschreibung (optional)", description),
    ],
    submitIcon: "check", submitLabel: "Speichern", focus: name,
    returnFocus: item ? `[data-interest-edit="${item.id}"]` : `[data-interest-add="${channel.id}"]`,
    onSubmit: () => (String(name.value ?? "").trim() === "" ? "Bitte einen Namen angeben."
      : ctx.actions.saveInterest({ id: item?.id ?? null, channelId: Number(target.value || channel.id), name: name.value, description: description.value })),
  });
}
