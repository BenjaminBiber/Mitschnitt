// Quellen unter #/sources: Liste, gruppiert nach Typ, an/aus, löschen; letzter Abruf, Fehler, Abrufweg. Hinzufügen im Dialog mit Prüfung je Typ.
import { el, icon, badge, pageBar, emptyState, loadingState, errorState } from "../ui.js";
import { dialogField, openDialog } from "../dialog.js";
import { formatDateTime } from "../format.js";
import { SOURCE_TYPES, fetchPathLabel, groupSources, sourceName, sourceStatus, typeInfo, validateSource } from "../source-format.js";

const STATUS_BADGE = { off: "muted", error: "warn", never: "muted", ok: "accent" };

export const sourcesView = {
  /** Zustandsteile, deren Änderung die Ansicht neu zeichnet. */
  keys: () => ["sources"],

  enter(ctx) {
    ctx.actions.loadSources();
  },

  render(state, ctx) {
    const loadable = state.sources;
    const items = loadable?.data?.items;
    if (!items) {
      if (loadable?.status === "error") {
        return errorState(`Quellen nicht verfügbar: ${loadable.error.message}`, { label: "Erneut versuchen", run: ctx.actions.loadSources });
      }
      return loadingState("Lade Quellen …");
    }

    const groups = groupSources(items);
    const open = () => openSourceDialog(ctx);
    const on = items.filter((source) => source.enabled).length;
    const failed = items.filter((source) => source.enabled && source.lastError).length;
    return el("div", { class: "source-view" },
      pageBar("Aus diesen Quellen sammelt jeder Lauf. Ausgeschaltete Quellen bleiben in der Liste und werden übersprungen.",
        [`${items.length} ${items.length === 1 ? "Quelle" : "Quellen"}`, `${on} an`, failed > 0 ? `${failed} mit Fehler` : "ohne Fehler"],
        el("button", { class: "button", type: "button", "data-action": "source-add", onclick: open }, icon("add"), "Quelle hinzufügen")),
      groups.length === 0
        ? emptyState("Noch keine Quelle eingetragen.", { label: "Quelle hinzufügen", run: open })
        : groups.map((group) => el("section", { class: "section source-group", "data-type": group.type },
          el("h2", {}, group.label, el("span", { class: "muted" }, ` · ${group.items.length}`)),
          el("ul", { class: "source-list" }, group.items.map((source) => row(source, ctx))))));
  },
};

function row(source, ctx) {
  const status = sourceStatus(source);
  const name = sourceName(source);
  return el("li", { class: `source-row${source.enabled ? "" : " source-row--off"}`, "data-id": source.id },
    el("div", { class: "source-row__main" },
      el("div", { class: "source-row__title" },
        el("strong", {}, name),
        source.label ? el("span", { class: "muted" }, source.value) : null,
        el("div", { class: "badges" },
          badge({ label: status.label, kind: STATUS_BADGE[status.kind] }),
          source.isShowcaseSource ? badge({ label: "Showcase", kind: "accent" }) : null)),
      el("div", { class: "card__meta" },
        el("span", {}, icon("schedule"), " ", source.lastFetchedAt ? `Zuletzt ${formatDateTime(source.lastFetchedAt)}` : "Noch nie abgerufen"),
        el("span", {}, icon("route"), " Abrufweg: ", fetchPathLabel(source))),
      source.lastError ? el("p", { class: "source-row__error", role: "note" }, icon("error_outline"), " ", source.lastError) : null),
    el("div", { class: "source-row__actions" },
      el("button", {
        class: "button button--secondary", type: "button", "data-action": "toggle", "aria-pressed": source.enabled ? "true" : "false",
        onclick: () => ctx.actions.toggleSource(source.id, !source.enabled),
      }, icon(source.enabled ? "toggle_on" : "toggle_off"), source.enabled ? "An" : "Aus"),
      el("button", {
        class: "button button--danger", type: "button", "data-action": "delete", "aria-label": `${name} löschen`,
        onclick: () => ctx.actions.deleteSource(source.id, name),
      }, icon("delete"))));
}

/** Dialog „Quelle hinzufügen“: Beschriftung und Beispiel des Wertfelds folgen dem Typ. */
function openSourceDialog(ctx) {
  const first = SOURCE_TYPES[0];
  const type = el("select", { id: "source-type", class: "field__input", name: "type" }, SOURCE_TYPES.map((t) => el("option", { value: t.type }, t.label)));
  const valueLabel = el("span", { class: "field__label" }, first.field);
  const value = el("input", { id: "source-value", class: "field__input", name: "value", type: "text", placeholder: first.placeholder, autocomplete: "off" });
  const label = el("input", { id: "source-label", class: "field__input", name: "label", type: "text", autocomplete: "off" });

  type.addEventListener("change", () => {
    const info = typeInfo(type.value);
    valueLabel.textContent = info.field;
    value.setAttribute("placeholder", info.placeholder);
  });

  return openDialog({
    area: "Quellen", title: "Quelle hinzufügen",
    intro: "Der Wert wird je Typ geprüft. Die neue Quelle ist sofort an und wird beim nächsten Lauf abgerufen.",
    body: [
      dialogField("source-type", "Typ", type),
      el("label", { class: "field", for: "source-value" }, valueLabel, value),
      dialogField("source-label", "Anzeigename (optional)", label),
    ],
    submitIcon: "add", submitLabel: "Hinzufügen", focus: type, returnFocus: "[data-action=source-add]",
    onSubmit: () => {
      const chosen = type.value ?? first.type, text = value.value ?? "";
      return validateSource(chosen, text) ?? ctx.actions.addSource({ type: chosen, value: text.trim(), label: (label.value ?? "").trim() || null });
    },
  });
}
