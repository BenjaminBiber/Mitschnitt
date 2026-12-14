// Bewegung, die Lage oder Zeit braucht (css/controls.css): gleitende Tintenmarke, Schieberegler mit Sprung, Auswahlliste,
// Ausholen erst nach einer Eingabe. enhance(root) läuft nach jedem Einhängen (app.js, dialog.js) und ist wiederholbar.
// Ohne echtes DOM (Tests) tut hier nichts etwas: Bausteine aus controls.js funktionieren auch ohne diese Ergänzungen.

const doc = () => globalThis.document;
const live = (node) => Boolean(node?.isConnected && typeof node.querySelectorAll === "function");
const all = (root, selector) => [...root.querySelectorAll(selector)];

/** Ob Bewegung reduziert ist (Systemeinstellung). */
export const reducedMotion = () => globalThis.window?.matchMedia?.("(prefers-reduced-motion: reduce)")?.matches === true;

/** Startet eine CSS-Animation neu, indem die Klasse kurz entfernt wird. */
export function replay(node, cls) {
  if (!node?.classList) return;
  node.classList.remove(cls);
  void node.offsetWidth;
  node.classList.add(cls);
}

// ---------- Ausholen nur nach einer Eingabe ----------
// Die Keyframes *-on/*-off hängen an [data-touched]; so laufen sie nicht beim ersten Zeichnen.
let touchWired = false;
function wireTouched() {
  if (touchWired || typeof doc()?.addEventListener !== "function") return;
  touchWired = true;
  doc().addEventListener("change", (event) => {
    event.target?.closest?.(".cb, .rd, .sw, .chip, .choice")?.setAttribute("data-touched", "");
  }, true);
  // Eine offene Auswahlliste schließt beim Klick daneben.
  doc().addEventListener("click", (event) => {
    for (const sel of all(doc(), ".sel.is-open")) if (!sel.contains(event.target)) setOpen(sel, false);
  });
  globalThis.window?.addEventListener?.("resize", () => {
    all(doc(), "[data-glide].has-ink").forEach((group) => placeGlide(group, false));
    all(doc(), ".sel.is-open").forEach((sel) => setOpen(sel, false));
  });
  // Die Liste liegt beim Öffnen in der obersten Ebene und steht fest am Knopf; scrollt etwas anderes als die Liste, schließt sie.
  doc().addEventListener("scroll", (event) => {
    for (const sel of all(doc(), ".sel.is-open")) if (!sel.querySelector(".sel__list")?.contains(event.target)) setOpen(sel, false);
  }, true);
}

// ---------- Gleitende Tintenmarke ----------
// data-glide="<Selektor der Einträge>"; aktiv ist der Eintrag mit aria-pressed/aria-selected="true" oder aria-current.
const isActive = (item) => item.getAttribute("aria-pressed") === "true" || item.getAttribute("aria-selected") === "true" || item.hasAttribute("aria-current");

/** Setzt die Marke auf den aktiven Eintrag; animate gleitet mit Ausholen dorthin. */
export function placeGlide(group, animate = true) {
  if (!live(group)) return;
  const ink = group.querySelector(":scope > .glide__ink");
  const item = all(group, group.dataset.glide).find(isActive);
  if (!ink) return;
  if (!item) {
    ink.style.width = "0px";
    return;
  }
  ink.classList.toggle("no-anim", !animate || reducedMotion());
  ink.style.transform = `translate(${item.offsetLeft}px,${item.offsetTop}px)`;
  ink.style.width = `${item.offsetWidth}px`;
  ink.style.height = `${item.offsetHeight}px`;
}

function enhanceGlide(root) {
  for (const group of all(root, "[data-glide]")) {
    if (group.querySelector(":scope > .glide__ink")) continue;
    const ink = doc().createElement("i");
    ink.className = "glide__ink";
    ink.setAttribute("aria-hidden", "true");
    group.append(ink);
    group.classList.add("has-ink");
    placeGlide(group, false);
    doc().fonts?.ready?.then(() => placeGlide(group, false));
  }
}

// ---------- Schieberegler ----------
function enhanceRange(rng) {
  const input = rng.querySelector("input[type=range]");
  if (!input || rng.querySelector(".rng__field")) return;
  const out = rng.querySelector("output");
  const unit = rng.dataset.unit ?? "";
  const min = Number(input.min || 0), max = Number(input.max || 100);
  const field = doc().createElement("div");
  field.className = "rng__field";
  const thumb = doc().createElement("span");
  thumb.className = "rng__thumb";
  input.replaceWith(field);
  field.append(input, thumb);

  const fraction = () => (Number(input.value) - min) / (max - min || 1);
  const show = (value) => { if (out) out.textContent = `${Math.round(value)}${unit}`; };
  const drop = (...names) => names.forEach((name) => rng.classList.remove(name));
  const sync = () => rng.style.setProperty("--pn", String(fraction()));
  let frame = 0, downX = 0, mode = "";
  // Während des Sprungs zählt die Anzeige mit dem Griff mit (der animierte Wert steht im berechneten Stil).
  const follow = () => {
    cancelAnimationFrame(frame);
    const tick = () => {
      const pn = parseFloat(getComputedStyle(rng).getPropertyValue("--pn"));
      if (Number.isFinite(pn)) show(min + Math.min(1, Math.max(0, pn)) * (max - min));
      if (rng.classList.contains("is-jump")) frame = requestAnimationFrame(tick);
    };
    frame = requestAnimationFrame(tick);
  };

  input.addEventListener("pointerdown", (event) => {
    const r = input.getBoundingClientRect();
    const thumbX = r.left + 9 + (r.width - 18) * fraction();
    downX = event.clientX;
    rng.classList.add("is-dragging");
    if (Math.abs(event.clientX - thumbX) > 12 && !reducedMotion()) {
      // Klick neben den Griff: springen mit Ausholen
      mode = "jump";
      drop("is-step");
      rng.classList.add("is-jump");
      replay(thumb, "jump");
      follow();
    } else mode = "drag";
  });
  input.addEventListener("pointermove", (event) => {
    // Wer nach dem Klick weiterzieht, bekommt den Griff wieder direkt unter den Finger.
    if (mode === "jump" && Math.abs(event.clientX - downX) > 4) { mode = "drag"; drop("is-jump"); }
  });
  globalThis.window?.addEventListener?.("pointerup", () => { drop("is-dragging"); if (mode === "drag") mode = ""; });
  rng.addEventListener("transitionend", (event) => {
    if (event.propertyName !== "--pn") return;
    drop("is-jump", "is-step");
    mode = "";
    show(Number(input.value));
  });
  input.addEventListener("keydown", () => { drop("is-jump"); rng.classList.add("is-step"); });
  input.addEventListener("input", () => {
    sync();
    if (!rng.classList.contains("is-jump")) show(Number(input.value));
  });
  sync();
  show(Number(input.value));
}

// ---------- Auswahlliste ----------
// Ersetzt ein natives select durch Knopf und Liste; das select bleibt als Wert und Formularfeld erhalten und bekommt
// bei einer Wahl ein change-Ereignis wie gewohnt.
// Die Liste öffnet als Popover in der obersten Ebene (über Dialogen, nicht abgeschnitten von scrollenden Behältern) und
// steht fest unter dem Knopf, bei zu wenig Platz darüber. Ohne Popover-API bleibt sie absolut unter dem Knopf.
const SEL_GAP = 6;
function placeList(button, list) {
  const rect = button.getBoundingClientRect();
  const height = Math.min(list.scrollHeight, 320);
  const below = globalThis.innerHeight - rect.bottom - SEL_GAP - 12;
  const up = below < height && rect.top > below;
  list.classList.toggle("is-up", up);
  list.style.left = `${rect.left}px`;
  list.style.width = `${rect.width}px`;
  list.style.top = up ? `${Math.max(8, rect.top - SEL_GAP - height)}px` : `${rect.bottom + SEL_GAP}px`;
  list.style.maxHeight = `${Math.max(120, up ? rect.top - SEL_GAP - 8 : below)}px`;
}

function setOpen(sel, open) {
  const button = sel.querySelector(".sel__btn");
  const list = sel.querySelector(".sel__list");
  if (list && typeof list.showPopover === "function") {
    clearTimeout(list._hide);
    if (open) {
      if (!list.matches(":popover-open")) list.showPopover();
      // Solange sie offen ist, folgt sie dem Knopf (etwa während ein Dialog noch einfliegt).
      let last = "";
      const follow = () => {
        if (!sel.classList.contains("is-open") || !sel.isConnected) return;
        const rect = button.getBoundingClientRect();
        const key = `${rect.left},${rect.top},${rect.width}`;
        if (key !== last) { last = key; placeList(button, list); }
        requestAnimationFrame(follow);
      };
      placeList(button, list);
      requestAnimationFrame(follow);
    } else if (list.matches(":popover-open")) {
      // erst nach dem Zuklappen aus der obersten Ebene nehmen
      list._hide = setTimeout(() => { if (!sel.classList.contains("is-open") && list.matches(":popover-open")) list.hidePopover(); }, reducedMotion() ? 0 : 280);
    }
  }
  sel.classList.toggle("is-open", open);
  button?.setAttribute("aria-expanded", String(open));
  const items = all(sel, ".sel__list li");
  const hot = items.findIndex((li) => li.getAttribute("aria-selected") === "true");
  items.forEach((li, i) => li.classList.toggle("is-hot", open && i === hot));
}

function enhanceSelect(select) {
  if (select.closest(".sel") || select.multiple || select.size > 1) return;
  const sel = doc().createElement("div");
  sel.className = "sel";
  select.replaceWith(sel);
  const button = doc().createElement("button");
  button.type = "button";
  button.className = "sel__btn";
  button.setAttribute("aria-haspopup", "listbox");
  button.setAttribute("aria-expanded", "false");
  const label = select.getAttribute("aria-label") ?? (select.id ? doc().querySelector(`label[for="${CSS.escape(select.id)}"]`)?.textContent : null);
  if (label) button.setAttribute("aria-label", label);
  button.disabled = select.disabled;
  const value = doc().createElement("span");
  const chevron = doc().createElement("span");
  chevron.className = "material-icons";
  chevron.setAttribute("aria-hidden", "true");
  chevron.textContent = "expand_more";
  button.append(value, chevron);
  const list = doc().createElement("ul");
  list.className = "sel__list";
  list.setAttribute("role", "listbox");
  if (typeof list.showPopover === "function") list.popover = "manual";
  sel.append(select, button, list);
  select.tabIndex = -1;
  // Ein Klick auf die Beschriftung des selects öffnet die Liste.
  if (select.id) {
    for (const lab of all(doc(), `label[for="${CSS.escape(select.id)}"]`)) lab.addEventListener("click", (event) => { event.preventDefault(); button.focus(); });
  }

  const render = () => {
    list.replaceChildren(...[...select.options].map((option) => {
      const li = doc().createElement("li");
      li.setAttribute("role", "option");
      li.dataset.value = option.value;
      li.setAttribute("aria-selected", String(option.selected));
      li.textContent = option.textContent;
      return li;
    }));
    value.textContent = select.selectedOptions[0]?.textContent ?? "";
  };
  const choose = (li) => {
    if (select.value !== li.dataset.value) {
      select.value = li.dataset.value;
      select.dispatchEvent(new Event("change", { bubbles: true }));
      select.dispatchEvent(new Event("input", { bubbles: true }));
    }
    render();
    setOpen(sel, false);
    button.focus();
  };
  button.addEventListener("click", () => setOpen(sel, !sel.classList.contains("is-open")));
  list.addEventListener("click", (event) => { const li = event.target.closest("li"); if (li) choose(li); });
  sel.addEventListener("keydown", (event) => {
    const items = all(list, "li");
    if (event.key === "Escape" && sel.classList.contains("is-open")) {
      event.preventDefault();
      event.stopPropagation();
      setOpen(sel, false);
      return;
    }
    if (!sel.classList.contains("is-open")) {
      if (["ArrowDown", "ArrowUp", "Enter", " "].includes(event.key) && event.target === button) { event.preventDefault(); setOpen(sel, true); }
      return;
    }
    let hot = items.findIndex((li) => li.classList.contains("is-hot"));
    if (event.key === "ArrowDown" || event.key === "ArrowUp") {
      event.preventDefault();
      hot = (hot + (event.key === "ArrowDown" ? 1 : -1) + items.length) % items.length;
      items.forEach((li, i) => li.classList.toggle("is-hot", i === hot));
      items[hot]?.scrollIntoView?.({ block: "nearest" });
    } else if (event.key === "Enter" || event.key === " ") {
      event.preventDefault();
      if (items[hot]) choose(items[hot]);
    } else if (event.key === "Tab") setOpen(sel, false);
  });
  select.addEventListener("change", render);
  render();
}

/** Ergänzt Bewegung und Verhalten unter root; bereits ergänzte Teile bleiben unberührt. */
export function enhance(root) {
  if (!live(root)) return;
  wireTouched();
  enhanceGlide(root);
  all(root, ".rng").forEach(enhanceRange);
  all(root, "select.input, select.field__input").forEach(enhanceSelect);
}
