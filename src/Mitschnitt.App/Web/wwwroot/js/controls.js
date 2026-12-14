// Bausteine der Bedienelemente (css/controls.css), gebaut mit el(): Schalter, Kästchen, Wochentage, Zahl mit Schritten,
// Segmente, Schieberegler, Textfeld mit Rahmen, Aufklappen. Sie funktionieren ohne Layout; Marke, Regler-Sprung und
// Ausholen ergänzt js/motion.js nach dem Einhängen.
import { el, icon, svg } from "./ui.js";
import { placeGlide, replay } from "./motion.js";

const tick = () => svg("svg", { viewBox: "0 0 24 24", "aria-hidden": "true" }, svg("path", { d: "M4 12.5l5 5L20 6.5" }));

/** Schalter für sofort wirksame An/Aus-Werte; die Beschriftung rollt zwischen „Aus“ und „An“. */
export function switchControl({ id, checked, label, onChange }) {
  return el("label", { class: "sw" },
    el("input", { type: "checkbox", id, checked: Boolean(checked), "aria-label": label, onchange: (event) => onChange(event.target.checked) }),
    el("span", { class: "sw__track", "aria-hidden": "true" }, el("span", { class: "sw__knob" })),
    el("span", { class: "sw__state", "aria-hidden": "true" }, el("span", {}, "Aus"), el("span", {}, "An")));
}

/** Kontrollkästchen mit gezeichnetem Haken; label/hint optional, sonst ariaLabel. */
export function checkBox({ id, checked, label, hint, ariaLabel, onChange }) {
  return el("label", { class: "cb" },
    el("input", { type: "checkbox", id, checked: Boolean(checked), "aria-label": ariaLabel, onchange: (event) => onChange(event.target.checked) }),
    el("span", { class: "cb__box", "aria-hidden": "true" }, tick()),
    label ? el("span", { class: "cb__text" }, el("b", {}, label), hint ? el("small", {}, hint) : null) : null);
}

/** Mehrfachwahl als Reihe von Feldern (Wochentage). items: [{ value, label, checked }]. */
export function chips(items, { ariaLabel, onChange }) {
  return el("div", { class: "chips", role: "group", "aria-label": ariaLabel },
    items.map((item) => el("label", { class: "chip" },
      el("input", { type: "checkbox", value: item.value, checked: Boolean(item.checked), onchange: (event) => onChange(item.value, event.target.checked) }),
      el("span", {}, item.label))));
}

/** Textfeld im Rahmen; das Eingabefeld bleibt das übergebene (id, Wert, Handler). lead: Icon links, unit: Einheit rechts. */
export function framed(input, { lead, unit, cls } = {}) {
  return el("div", { class: `in${cls ? ` ${cls}` : ""}` },
    lead ? el("span", { class: "material-icons lead", "aria-hidden": "true" }, lead) : null,
    input,
    unit ? el("span", { class: "unit" }, unit) : null);
}

/**
 * Zahl mit Schritten: Minus, Wert, Einheit, Plus. Der Wert rollt in Richtung der Änderung; an der Grenze rüttelt das Feld.
 * Eingetippte Werte gehen roh an onInput (die Vorprüfung meldet Ungültiges), Schritte als Zahl an onInput.
 */
export function stepper({ id, value, min, max, step = 1, unit, label, invalid, onInput }) {
  const input = el("input", {
    type: "number", id, value: value ?? "", min, max, step, inputmode: "numeric", "aria-label": label,
    "aria-invalid": invalid ? "true" : null, oninput: (event) => onInput(event.target.value),
  });
  const val = el("span", { class: "num__val" }, input);
  const box = el("div", { class: "num" });
  const go = (dir) => {
    const current = Number(String(input.value ?? "").replace(",", "."));
    const base = Number.isFinite(current) ? current : (min ?? 0);
    const lower = min ?? -Infinity, upper = max ?? Infinity;
    const next = Math.min(upper, Math.max(lower, Math.round((base + dir * step) / step) * step));
    if (next === current) {
      replay(box, "shake");
      return;
    }
    input.value = String(next);
    input.setAttribute?.("value", String(next));
    replay(val, dir > 0 ? "up" : "down");
    onInput(String(next));
  };
  input.addEventListener("keydown", (event) => {
    if (event.key === "ArrowUp" || event.key === "ArrowDown") {
      event.preventDefault?.();
      go(event.key === "ArrowUp" ? 1 : -1);
    }
  });
  box.append(
    el("button", { type: "button", "aria-label": `${label ?? "Wert"} verringern`, onclick: () => go(-1) }, icon("remove")),
    val,
    unit ? el("span", { class: "unit" }, unit) : "",
    el("button", { type: "button", "aria-label": `${label ?? "Wert"} erhöhen`, onclick: () => go(1) }, icon("add")));
  return box;
}

/**
 * Einfachwahl als Segmente mit gleitender Tintenmarke. options: [{ id, label, icon }]. Ein Wert, den keine Option kennt,
 * erscheint als zusätzliches gewähltes Segment.
 */
export function segment({ value, options, ariaLabel, small, onChange }) {
  const list = options.some((o) => o.id === value) || value === undefined || value === null || value === ""
    ? options : [...options, { id: value, label: value }];
  const group = el("div", { class: `seg${small ? " seg--sm" : ""}`, role: "group", "aria-label": ariaLabel, "data-glide": "button" });
  const buttons = list.map((option) => el("button", {
    type: "button", "data-value": option.id, "aria-pressed": option.id === value ? "true" : "false",
    onclick: () => {
      if (buttons[list.indexOf(option)].getAttribute("aria-pressed") === "true") return;
      buttons.forEach((b, i) => b.setAttribute("aria-pressed", list[i] === option ? "true" : "false"));
      placeGlide(group, true);
      onChange(option.id);
    },
    onkeydown: (event) => {
      const step = { ArrowRight: 1, ArrowLeft: -1 }[event.key];
      if (!step) return;
      event.preventDefault?.();
      const next = buttons[(list.indexOf(option) + step + buttons.length) % buttons.length];
      next.focus?.();
      next.click();
    },
  }, option.icon ? icon(option.icon) : null, option.label));
  group.append(...buttons);
  return group;
}

/** Schieberegler mit Wertanzeige; js/motion.js ergänzt Griff und Sprung mit Ausholen. */
export function slider({ id, value, min, max, unit = "", label, onInput }) {
  return el("div", { class: "rng", "data-unit": unit },
    el("input", { type: "range", id, min, max, value: value ?? min, "aria-label": label, oninput: (event) => onInput(Number(event.target.value)) }),
    el("output", { for: id }, `${value ?? min}${unit}`));
}

/** Aufklappbarer Bereich; das Plus dreht zum Kreuz. */
export function disclosure(label, body, { open = false } = {}) {
  const node = el("div", { class: "disc", "data-open": open ? "" : null });
  const button = el("button", {
    type: "button", "aria-expanded": open ? "true" : "false",
    onclick: () => {
      const next = button.getAttribute("aria-expanded") !== "true";
      button.setAttribute("aria-expanded", String(next));
      if (next) node.setAttribute("data-open", "");
      else node.removeAttribute("data-open");
    },
  }, label, icon("add"));
  node.append(button, el("div", { class: "disc__body" }, el("div", {}, body)));
  return node;
}
