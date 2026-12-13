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

const SVG_NS = "http://www.w3.org/2000/svg";

/** Wie el(), aber für SVG-Elemente: svg("circle", { cx: 1, cy: 2, r: 3 }). */
export function svg(tag, attributes = {}, ...children) {
  const node = document.createElementNS ? document.createElementNS(SVG_NS, tag) : document.createElement(tag);
  for (const [name, value] of Object.entries(attributes ?? {})) {
    if (value === null || value === undefined || value === false) continue;
    node.setAttribute(name, String(value));
  }
  for (const child of children.flat(Infinity)) {
    if (child === null || child === undefined || child === false) continue;
    node.append(child instanceof Node ? child : document.createTextNode(String(child)));
  }
  return node;
}

/** Zeichen aus dem Icon-Vorrat in index.html (#i-arrow, #i-play, #i-reel …). */
export function sprite(id, className = "sprite") {
  return svg("svg", { class: className, "aria-hidden": "true", focusable: "false" }, svg("use", { href: `#${id}` }));
}

/** Kennzeichen { label, kind } als Pille; kind: accent, warn, muted. */
export function badge({ label, kind }) {
  return el("span", { class: `badge badge--${kind ?? "muted"}` }, label);
}

/** Link nach außen; die App öffnet ihn im Standardbrowser. url muss vorher geprüft sein (safeHttpUrl). */
export function externalLink(url, ...children) {
  return el("a", { href: url, target: "_blank", rel: "noopener noreferrer" }, ...children);
}

/**
 * Kennzahl einer flachen Leiste (.kpis): Beschriftung, Wert, eine Zeile Beiwerk. Mit href ist die ganze Kachel der Link;
 * extra hängt z. B. einen Knopf an, kind: "error" färbt den Wert.
 */
export function kpi({ label, value, sub, href, kind, extra }) {
  const text = el("span", {}, value);
  return el("div", { class: `kpi${kind ? ` kpi--${kind}` : ""}` },
    el("span", { class: "kpi__label" }, label),
    href ? el("a", { class: "kpi__value", href, "aria-label": `${label}: ${value}` }, text) : el("span", { class: "kpi__value" }, text),
    sub ? el("span", { class: "kpi__sub" }, sub) : null,
    href ? sprite("i-arrow", "kpi__go") : null,
    extra ?? null);
}

/** Kopf eines Bereichs: links Erklärung und Zählung, rechts der Knopf, der den Dialog öffnet. */
export function pageBar(text, counts, action) {
  return el("div", { class: "page-bar" },
    el("div", { class: "page-bar__text" },
      el("p", { class: "muted" }, text),
      counts?.length ? el("div", { class: "card__meta" }, counts.map((count) => el("span", {}, count))) : null),
    action ?? null);
}

/** Setzt CSS-Variablen an einem Knoten (Balkenhöhen, Füllstände); style-Attribute im Markup verbietet die Content-Security-Policy. */
export function cssVars(node, vars) {
  for (const [name, value] of Object.entries(vars)) node.style?.setProperty(name, String(value));
  return node;
}

function stateBox(kind, iconName, text, action) {
  return el("div", { class: `state state--${kind}`, role: kind === "error" ? "alert" : "status" },
    kind === "loading" ? sprite("i-reel") : icon(iconName),
    el("p", {}, text),
    action ? el("button", { class: "button", type: "button", onclick: action.run }, action.label) : null);
}

export const emptyState = (text, action) => stateBox("empty", "inbox", text, action);
export const loadingState = (text = "Lädt …") => stateBox("loading", "hourglass_empty", text);
export const errorState = (text, action) => stateBox("error", "error_outline", text, action);
