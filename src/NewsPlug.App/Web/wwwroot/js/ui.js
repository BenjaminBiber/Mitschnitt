// DOM-Hilfen: Elemente bauen, Icons, Leer-/Lade-/Fehlerzustände.

/** el("div", { class: "card", onclick: fn }, "Text", child) */
export function el(tag, attributes = {}, ...children) {
  const node = document.createElement(tag);
  for (const [name, value] of Object.entries(attributes ?? {})) {
    if (value === null || value === undefined || value === false) continue;
    if (name.startsWith("on") && typeof value === "function") {
      node.addEventListener(name.slice(2), value);
    } else {
      node.setAttribute(name, value === true ? "" : String(value));
    }
  }
  for (const child of children.flat(Infinity)) {
    if (child === null || child === undefined || child === false) continue;
    node.append(child instanceof Node ? child : document.createTextNode(String(child)));
  }
  return node;
}

export function icon(name) {
  return el("span", { class: "material-icons", "aria-hidden": "true" }, name);
}

/** Kennzeichen { label, kind } als Pille; kind: accent, warn, muted. */
export function badge({ label, kind }) {
  return el("span", { class: `badge badge--${kind ?? "muted"}` }, label);
}

/** Link nach außen; die App öffnet ihn im Standardbrowser. url muss vorher geprüft sein (safeHttpUrl). */
export function externalLink(url, ...children) {
  return el("a", { href: url, target: "_blank", rel: "noopener noreferrer" }, ...children);
}

function stateBox(kind, iconName, text, action) {
  return el("div", { class: `state state--${kind}`, role: kind === "error" ? "alert" : "status" },
    icon(iconName),
    el("p", {}, text),
    action ? el("button", { class: "button", type: "button", onclick: action.run }, action.label) : null);
}

export const emptyState = (text, action) => stateBox("empty", "inbox", text, action);
export const loadingState = (text = "Lädt …") => stateBox("loading", "hourglass_empty", text);
export const errorState = (text, action) => stateBox("error", "error_outline", text, action);
