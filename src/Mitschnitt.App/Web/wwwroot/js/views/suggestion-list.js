// Liste der Quellenvorschläge zum Anhaken, gruppiert nach Kachel. Genutzt in der Ersteinrichtung, im Dialog „Vorschläge
// für deine Themen“ und für die Vorschläge von Claude. Schon eingetragene Quellen stehen da, sind aber nicht anwählbar.
import { el, badge } from "../ui.js";
import { checkBox } from "../controls.js";
import { accessInfo, groupSuggestions, suggestionKey, suggestionMeta } from "../suggestion-format.js";

/**
 * items: Vorschläge, picks: angehakte Schlüssel, onToggle(key, on). idPrefix macht die IDs der Kästchen eindeutig.
 * Gibt eine <div class="suggestions"> zurück.
 */
export function suggestionList(items, picks, onToggle, idPrefix = "suggestion") {
  const chosen = new Set(Array.isArray(picks) ? picks : []);
  let n = 0;
  return el("div", { class: "suggestions" }, groupSuggestions(items).map((group) =>
    el("section", { class: "suggestions__group" },
      el("h4", { class: "suggestions__title" }, group.title),
      el("ul", { class: "suggestions__list" }, group.items.map((item) => row(item, chosen, onToggle, `${idPrefix}-${n++}`))))));
}

function row(item, chosen, onToggle, id) {
  const key = suggestionKey(item);
  const access = accessInfo(item.access);
  const probe = item.probe && item.probe.ok === false ? el("small", { class: "suggestions__probe is-error", role: "note" }, item.probe.message ?? "Nicht erreichbar.") : null;
  const hint = [suggestionMeta(item), item.reason].filter(Boolean).join(" – ");
  return el("li", { class: `suggestions__item${item.exists ? " is-there" : ""}`, "data-key": key },
    item.exists
      ? el("div", { class: "cb is-static" }, el("span", { class: "cb__text" }, el("b", {}, item.label), el("small", {}, hint)))
      : checkBox({ id, checked: chosen.has(key), label: item.label, hint, onChange: (on) => onToggle(key, on) }),
    el("span", { class: "suggestions__badges" },
      item.exists ? badge({ label: "schon da", kind: "muted" }) : null,
      item.access !== "free" ? badge(access) : null,
      item.checked === false ? badge({ label: "ungeprüft", kind: "muted" }) : null),
    probe);
}
