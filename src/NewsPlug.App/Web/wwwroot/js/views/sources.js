// Quellen unter #/sources: gruppiert nach Typ, an/aus, löschen, hinzufügen mit Prüfung je Typ; letzter Abruf, Fehler, Abrufweg.
import { el, icon, badge, emptyState, loadingState, errorState } from "../ui.js";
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
    return el("div", { class: "source-view" },
      addForm(ctx),
      groups.length === 0
        ? emptyState("Noch keine Quelle – oben eine hinzufügen.")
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

function addForm(ctx) {
  const first = SOURCE_TYPES[0];
  const typeSelect = el("select", { id: "source-type", name: "type" },
    SOURCE_TYPES.map((t) => el("option", { value: t.type }, t.label)));
  const valueLabel = el("span", {}, first.field);
  const valueInput = el("input", { id: "source-value", name: "value", type: "text", placeholder: first.placeholder, autocomplete: "off" });
  const labelInput = el("input", { id: "source-label", name: "label", type: "text", placeholder: "optional", autocomplete: "off" });
  const message = el("p", { class: "source-form__error", role: "alert" });

  typeSelect.addEventListener("change", () => {
    const info = typeInfo(typeSelect.value);
    valueLabel.textContent = info.field;
    valueInput.setAttribute("placeholder", info.placeholder);
    message.textContent = "";
  });

  const submit = async () => {
    const type = typeSelect.value ?? first.type;
    const value = valueInput.value ?? "";
    const error = validateSource(type, value);
    if (error) {
      message.textContent = error;
      return;
    }
    message.textContent = "";
    const failure = await ctx.actions.addSource({ type, value: value.trim(), label: (labelInput.value ?? "").trim() || null });
    if (failure) message.textContent = failure;
  };

  return el("section", { class: "section source-form" },
    el("h2", {}, "Quelle hinzufügen"),
    el("div", { class: "source-form__fields" },
      el("label", {}, el("span", {}, "Typ"), typeSelect),
      el("label", {}, valueLabel, valueInput),
      el("label", {}, el("span", {}, "Anzeigename"), labelInput),
      el("button", { class: "button", type: "button", "data-action": "add", onclick: submit }, icon("add"), "Hinzufügen")),
    message);
}
