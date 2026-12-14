// Prototyp: Verhalten der Bausteine aus shared.css. Ohne Abhängigkeiten, nur für die Prototypen.
(() => {

const $ = (sel, root = document) => root.querySelector(sel);
const $$ = (sel, root = document) => [...root.querySelectorAll(sel)];
const reduced = () => document.documentElement.classList.contains("reduce") || matchMedia("(prefers-reduced-motion: reduce)").matches;

/** Startet eine CSS-Animation neu, indem die Klasse kurz entfernt wird. */
function replay(node, cls) {
  node.classList.remove(cls);
  void node.offsetWidth;
  node.classList.add(cls);
}

// ---------- Gleitende Tintenmarke: Reiter, Segmente, Navigation ----------
// data-glide="<Selektor der Einträge>"; aktiv ist der Eintrag mit aria-selected/aria-pressed="true".
const isActive = (item) => item.getAttribute("aria-selected") === "true" || item.getAttribute("aria-pressed") === "true";

function placeInk(group, animate) {
  const ink = group.querySelector(":scope > .glide__ink");
  const item = $$(group.dataset.glide, group).find(isActive);
  if (!ink || !item) return;
  ink.classList.toggle("no-anim", !animate || reduced());
  ink.style.transform = `translate(${item.offsetLeft}px,${item.offsetTop}px)`;
  ink.style.width = `${item.offsetWidth}px`;
  ink.style.height = `${item.offsetHeight}px`;
}

function initGlide(root = document) {
  for (const group of $$("[data-glide]", root)) {
    if (group.dataset.glideReady) continue;
    group.dataset.glideReady = "1";
    group.append(Object.assign(document.createElement("i"), { className: "glide__ink", ariaHidden: "true" }));
    const items = () => $$(group.dataset.glide, group);
    const attr = items()[0]?.hasAttribute("aria-pressed") ? "aria-pressed" : "aria-selected";
    group.addEventListener("click", (event) => {
      const item = event.target.closest(group.dataset.glide);
      if (!item || !group.contains(item) || isActive(item)) return;
      const list = items();
      const from = list.findIndex(isActive);
      list.forEach((i) => i.setAttribute(attr, String(i === item)));
      placeInk(group, true);
      group.dispatchEvent(new CustomEvent("glide", { detail: { from, to: list.indexOf(item), item } }));
    });
    group.addEventListener("keydown", (event) => {
      const list = items();
      const index = list.indexOf(document.activeElement);
      if (index < 0) return;
      const vertical = group.dataset.glideAxis === "y";
      const step = { ArrowRight: 1, ArrowLeft: -1, ArrowDown: 1, ArrowUp: -1 }[event.key];
      if (!step || (vertical && Math.abs(step) && /Left|Right/.test(event.key))) return;
      event.preventDefault();
      const next = list[(index + step + list.length) % list.length];
      next.focus();
      next.click();
    });
    requestAnimationFrame(() => placeInk(group, false));
  }
}
addEventListener("resize", () => $$("[data-glide]").forEach((g) => placeInk(g, false)));
document.fonts?.ready.then(() => $$("[data-glide]").forEach((g) => placeInk(g, false)));

// ---------- Zahl mit Schritten ----------
function initSteppers(root = document) {
  for (const num of $$(".num", root)) {
    const input = $("input", num), val = $(".num__val", num);
    const set = (value, dir) => {
      const min = Number(input.min || -Infinity), max = Number(input.max || Infinity), step = Number(input.step || 1);
      const next = Math.min(max, Math.max(min, value));
      if (next === Number(input.value)) {
        replay(num, "shake");
        return;
      }
      input.value = String(Math.round(next / step) * step);
      replay(val, dir > 0 ? "up" : "down");
      input.dispatchEvent(new Event("input", { bubbles: true }));
    };
    for (const button of $$("button[data-step]", num)) {
      button.addEventListener("click", () => set(Number(input.value) + Number(button.dataset.step) * Number(input.step || 1), Number(button.dataset.step)));
    }
    input.addEventListener("keydown", (event) => {
      if (event.key === "ArrowUp" || event.key === "ArrowDown") {
        event.preventDefault();
        const dir = event.key === "ArrowUp" ? 1 : -1;
        set(Number(input.value) + dir * Number(input.step || 1), dir);
      }
    });
  }
}

// ---------- Auswahlliste ----------
function initSelects(root = document) {
  for (const sel of $$(".sel", root)) {
    const button = $(".sel__btn", sel), list = $(".sel__list", sel), label = $(".sel__value", sel);
    const options = () => $$("li", list);
    let hot = -1;
    const open = (yes) => {
      sel.classList.toggle("is-open", yes);
      button.setAttribute("aria-expanded", String(yes));
      hot = options().findIndex((o) => o.getAttribute("aria-selected") === "true");
      options().forEach((o, i) => o.classList.toggle("is-hot", i === hot));
    };
    const choose = (option) => {
      options().forEach((o) => o.setAttribute("aria-selected", String(o === option)));
      label.textContent = option.dataset.label ?? option.firstChild.textContent.trim();
      sel.dataset.value = option.dataset.value;
      sel.dispatchEvent(new CustomEvent("change", { bubbles: true }));
      open(false);
      button.focus();
    };
    button.addEventListener("click", () => open(!sel.classList.contains("is-open")));
    list.addEventListener("click", (event) => { const o = event.target.closest("li"); if (o) choose(o); });
    sel.addEventListener("keydown", (event) => {
      const items = options();
      if (event.key === "Escape") return open(false);
      if (!sel.classList.contains("is-open")) {
        if (["ArrowDown", "Enter", " "].includes(event.key)) { event.preventDefault(); open(true); }
        return;
      }
      if (event.key === "ArrowDown" || event.key === "ArrowUp") {
        event.preventDefault();
        hot = (hot + (event.key === "ArrowDown" ? 1 : -1) + items.length) % items.length;
        items.forEach((o, i) => o.classList.toggle("is-hot", i === hot));
      } else if (event.key === "Enter" || event.key === " ") {
        event.preventDefault();
        if (items[hot]) choose(items[hot]);
      }
    });
    document.addEventListener("click", (event) => { if (!sel.contains(event.target)) open(false); });
  }
}

// ---------- Schieberegler ----------
function initRanges(root = document) {
  for (const rng of $$(".rng", root)) {
    const input = $("input", rng), out = $("output", rng);
    const unit = rng.dataset.unit ?? "";
    const min = Number(input.min || 0), max = Number(input.max || 100);
    const field = document.createElement("div");
    field.className = "rng__field";
    const thumb = document.createElement("span");
    thumb.className = "rng__thumb";
    input.replaceWith(field);
    field.append(input, thumb);

    const fraction = () => (input.value - min) / (max - min);
    const show = (value) => { if (out) out.textContent = `${Math.round(value)}${unit}`; };
    const drop = (...names) => names.forEach((name) => rng.classList.toggle(name, false));
    let frame = 0;
    // Während des Sprungs zählt die Anzeige mit dem Griff mit (der animierte Wert steht im berechneten Stil).
    const follow = () => {
      cancelAnimationFrame(frame);
      const tick = () => {
        const pn = parseFloat(getComputedStyle(rng).getPropertyValue("--pn"));
        show(min + Math.min(1, Math.max(0, pn)) * (max - min));
        if (rng.classList.contains("is-jump")) frame = requestAnimationFrame(tick);
      };
      frame = requestAnimationFrame(tick);
    };
    const sync = () => rng.style.setProperty("--pn", String(fraction()));

    let downX = 0, mode = "";
    input.addEventListener("pointerdown", (event) => {
      const r = input.getBoundingClientRect();
      const thumbX = r.left + 9 + (r.width - 18) * fraction();
      downX = event.clientX;
      rng.classList.add("is-dragging");
      if (Math.abs(event.clientX - thumbX) > 12) {
        // Klick neben den Griff: springen mit Ausholen
        mode = "jump";
        drop("is-step");
        rng.classList.add("is-jump");
        replay(thumb, "jump");
        follow();
      } else mode = "drag";
    });
    input.addEventListener("pointermove", (event) => {
      // Wer nach dem Klick weiterzieht, bekommt den Griff wieder direkt unter den Finger
      if (mode === "jump" && Math.abs(event.clientX - downX) > 4) { mode = "drag"; drop("is-jump"); }
    });
    addEventListener("pointerup", () => { drop("is-dragging"); if (mode === "drag") mode = ""; });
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
}

// ---------- Aufklappen ----------
function initDisclosures(root = document) {
  for (const disc of $$(".disc", root)) {
    const button = $(":scope > button", disc);
    button.addEventListener("click", () => {
      const open = !disc.classList.contains("is-open");
      disc.classList.toggle("is-open", open);
      button.setAttribute("aria-expanded", String(open));
    });
  }
}

// ---------- Knopf mit Laufzustand ----------
function busyThenDone(button, ms = 1300) {
  if (button.classList.contains("is-busy")) return;
  button.classList.add("is-busy");
  setTimeout(() => {
    button.classList.remove("is-busy");
    button.classList.add("is-done");
    setTimeout(() => button.classList.remove("is-done"), 1600);
  }, ms);
}

// ---------- Meldung ----------
function showMessage(host, kind, text) {
  const ok = kind !== "error";
  const node = document.createElement("p");
  node.className = `msg${ok ? "" : " msg--error"}`;
  node.setAttribute("role", ok ? "status" : "alert");
  node.innerHTML = ok
    ? `<svg class="ok-icon" width="18" height="18" viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="10" fill="none" stroke="#e8541c" stroke-width="2.2"/><path d="M7 12.5l3.4 3.4L17 9" fill="none" stroke="#0c0c0c" stroke-width="2.4"/></svg>`
    : `<span class="mi" aria-hidden="true">error_outline</span>`;
  node.append(Object.assign(document.createElement("span"), { textContent: text }));
  node.append(Object.assign(document.createElement("i"), { className: "msg__timer" }));
  host.replaceChildren(node);
  node.querySelector(".msg__timer").addEventListener("animationend", () => {
    node.classList.add("is-leaving");
    node.addEventListener("animationend", () => node.remove(), { once: true });
  });
}

// ---------- Prototyp-Schalter: Zeitlupe und reduzierte Bewegung ----------
function initMotionControls() {
  $("#slow")?.addEventListener("change", (event) => document.documentElement.style.setProperty("--slow", event.target.checked ? "4" : "1"));
  $("#reduce")?.addEventListener("change", (event) => document.documentElement.classList.toggle("reduce", event.target.checked));
  // Knopf-Variante B (oranger 3D-Rand) für alle Knöpfe; gilt auch im anderen Prototyp
  const b = $("#btnb");
  const setB = (on) => { document.documentElement.classList.toggle("btn-b", on); try { localStorage.setItem("mitschnitt-btn-b", on ? "1" : "0"); } catch {} };
  let stored = false;
  try { stored = localStorage.getItem("mitschnitt-btn-b") === "1"; } catch {}
  document.documentElement.classList.toggle("btn-b", stored);
  if (b) { b.checked = stored; b.addEventListener("change", () => setB(b.checked)); }
}

// Ausholen beim Wechsel nur nach einer Eingabe, nicht beim ersten Zeichnen
document.addEventListener("change", (event) => {
  event.target.closest?.(".cb, .rd, .chip, .tile, .sw, .choice")?.setAttribute("data-touched", "");
}, true);

function initAll(root = document) {
  initGlide(root);
  initSteppers(root);
  initSelects(root);
  initRanges(root);
  initDisclosures(root);
  initMotionControls();
}

window.Proto = { replay, initGlide, initSteppers, initSelects, initRanges, initDisclosures, busyThenDone, showMessage, initMotionControls, initAll };
})();
