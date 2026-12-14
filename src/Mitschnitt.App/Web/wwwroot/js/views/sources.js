// Quellen unter #/sources: je Typ ein Abschnitt (untereinander) unter einem Trennstrich mit Anbieter-Zeichen, darin die Quellen als
// Kacheln (an/aus, sperren, löschen, letzter Abruf, Abrufweg, Fehler). Hinzufügen im Dialog mit Prüfung je Typ.
// Darunter die Sperrliste (spec.md › FR-056): ansehen, hinzufügen, aufheben.
import { el, icon, badge, sprite, pageBar, emptyState, loadingState, errorState } from "../ui.js";
import { switchControl } from "../controls.js";
import { dialogField, openDialog } from "../dialog.js";
import { formatShortDateTime } from "../format.js";
import { SOURCE_TYPES, fetchPathLabel, groupSources, sourceMark, sourceName, typeInfo, validateSource } from "../source-format.js";
import { BLOCK_KINDS, blockKindInfo, blockLabel, sourceBlockable, validateBlock } from "../blocklist-format.js";


export const sourcesView = {
  /** Zustandsteile, deren Änderung die Ansicht neu zeichnet. */
  keys: () => ["sources", "blocks"],

  enter(ctx) {
    ctx.actions.loadSources();
    ctx.actions.loadBlocks?.();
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
        : el("div", { class: "source-groups" }, groups.map((group) => groupSection(group, ctx))),
      blockSection(state.blocks, ctx));
  },
};

// Sperrliste unter den Quellen: Trennstrich wie bei den Typen, darunter je Sperre eine Zeile mit „Aufheben“.
function blockSection(loadable, ctx) {
  const items = loadable?.data?.items;
  const open = () => openBlockDialog(ctx);
  const body = items
    ? items.length === 0
      ? el("p", { class: "muted source-blocks__empty" }, "Nichts gesperrt. Gesperrte Domains und Konten tauchen in keinem Lauf mehr auf.")
      : el("ul", { class: "source-blocks" }, items.map((block) => blockRow(block, ctx)))
    : loadable?.status === "error"
      ? el("p", { class: "form-error" }, `Sperrliste nicht verfügbar: ${loadable.error.message}`)
      : el("p", { class: "muted" }, "Lade Sperrliste …");
  return el("section", { class: "source-group source-group--blocks", "data-section": "blocks" },
    el("h2", { class: "source-group__rule" },
      icon("block"),
      el("span", {}, "Gesperrt"),
      el("span", { class: "source-group__count" }, items ? String(items.length) : "")),
    el("p", { class: "muted" }, "Gesperrtes wird nicht gesammelt, nicht als Beleg genannt und nicht vorgeschlagen. Eine Domain sperrt auch ihre Unterdomains."),
    body,
    el("button", { class: "button button--secondary", type: "button", "data-action": "block-add", onclick: open }, icon("block"), "Sperre hinzufügen"));
}

function blockRow(block, ctx) {
  const label = blockLabel(block);
  return el("li", { class: "source-blocks__item", "data-id": block.id },
    el("span", { class: "source-blocks__kind" }, blockKindInfo(block.kind).label),
    el("strong", {}, label),
    el("button", {
      class: "button button--secondary source-blocks__remove", type: "button", "data-action": "unblock", "aria-label": `Sperre für ${label} aufheben`,
      onclick: () => ctx.actions.removeBlock(block.id, label),
    }, icon("undo"), "Aufheben"));
}

/** Dialog „Sperre hinzufügen“: Art und Wert; der Wert darf auch eine Adresse sein. */
function openBlockDialog(ctx) {
  const first = BLOCK_KINDS[0];
  const kind = el("select", { id: "block-kind", class: "field__input", name: "kind" }, BLOCK_KINDS.map((k) => el("option", { value: k.kind }, k.label)));
  const valueLabel = el("span", { class: "field__label" }, first.field);
  const value = el("input", { id: "block-value", class: "field__input", name: "value", type: "text", placeholder: first.placeholder, autocomplete: "off" });
  const hint = el("span", { class: "field__hint" }, first.hint);

  kind.addEventListener("change", () => {
    const info = blockKindInfo(kind.value);
    valueLabel.textContent = info.field;
    value.setAttribute("placeholder", info.placeholder);
    hint.textContent = info.hint;
  });

  return openDialog({
    title: "Sperre hinzufügen",
    intro: "Gesperrtes taucht in keinem Lauf mehr auf: nicht als Kandidat, nicht als Beleg und nicht in Quellen-Paketen.",
    body: [
      dialogField("block-kind", "Art", kind),
      el("label", { class: "field", for: "block-value" }, valueLabel, value, hint),
    ],
    submitIcon: "block", submitLabel: "Sperren", focus: kind, returnFocus: "[data-action=block-add]",
    onSubmit: () => {
      const chosen = kind.value ?? first.kind, text = value.value ?? "";
      return validateBlock(chosen, text) ?? ctx.actions.addBlock({ kind: chosen, value: text.trim() });
    },
  });
}

// Abschnitt je Typ: Trennstrich mit Zeichen, Name und Zählung, darunter die Kacheln. Die Abschnitte stehen untereinander.
function groupSection(group, ctx) {
  const mark = sourceMark(group.type);
  const on = group.items.filter((source) => source.enabled).length;
  return el("section", { class: "source-group", "data-type": group.type },
    el("h2", { class: "source-group__rule" },
      mark ? sprite(mark, "source-group__mark") : null,
      el("span", {}, group.label),
      el("span", { class: "source-group__count" }, group.items.length === on ? `${on}` : `${on} von ${group.items.length} an`)),
    el("ul", { class: "source-tiles" }, group.items.map((source) => tile(source, ctx))));
}

// Kachel mit fester Form, damit alle gleich hoch sind: Kopf mit Schalter, Name und Löschen; unter dem Namen eine
// Zeile, die den letzten Fehler zeigt oder sonst den Wert hinter dem Anzeigenamen (oder leer bleibt); darunter eine
// Zeile mit letztem Abruf, Abrufweg und Showcase. Jede Zeile ist einzeilig, der volle Text steht im Tooltip.
// Aus = gestrichelt, Fehler = orangener Rand links.
function tile(source, ctx) {
  const name = sourceName(source);
  const error = source.enabled && source.lastError ? source.lastError : null;
  const sub = error ?? (source.label ? source.value : "");
  const route = fetchPathLabel(source);
  return el("li", { class: `source-tile${source.enabled ? "" : " is-off"}${error ? " has-error" : ""}${source.blocked ? " is-blocked" : ""}`, "data-id": source.id },
    el("div", { class: "source-tile__head" },
      switchControl({ id: `source-on-${source.id}`, checked: source.enabled, label: `${name} abrufen`,
        onChange: (on) => ctx.actions.toggleSource(source.id, on) }),
      el("div", { class: "source-tile__name" },
        el("strong", { title: source.label ? `${name} · ${source.value}` : name }, name),
        el("span", { class: `source-tile__sub${error ? " is-error" : ""}`, title: sub || null, role: error ? "note" : null },
          error ? icon("error_outline") : null, sub)),
      sourceBlockable(source) ? el("button", {
        class: "button button--secondary button--icon source-tile__block", type: "button", "data-action": "block", "aria-label": `${name} sperren`, title: "Sperren",
        onclick: () => ctx.actions.blockSource(source.id, name),
      }, icon("block")) : null,
      el("button", {
        class: "button button--danger button--icon source-tile__delete", type: "button", "data-action": "delete", "aria-label": `${name} löschen`, title: "Löschen",
        onclick: () => ctx.actions.deleteSource(source.id, name),
      }, icon("delete"))),
    el("p", { class: "source-tile__meta" },
      el("span", { title: "Letzter Abruf" }, icon("schedule"), source.lastFetchedAt ? formatShortDateTime(source.lastFetchedAt) : "Noch nie abgerufen"),
      el("span", { class: "source-tile__route", title: `Abrufweg: ${route}` }, icon("route"), el("span", {}, route)),
      source.isShowcaseSource ? badge({ label: "Showcase", kind: "accent" }) : null,
      source.blocked ? badge({ label: "gesperrt", kind: "warn" }) : null));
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
    title: "Quelle hinzufügen",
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
