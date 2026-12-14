// Bildansicht: Abbildungen aus den Berichten im Vollbild und in Farbe. Das Bild wächst mit Ausholen aus dem
// Vorschaubild heraus, die Farbe blendet danach ein; beim Schließen fliegt es grau zurück.
import { el, icon } from "./ui.js";
import { reducedMotion } from "./motion.js";

const ANTIC = "cubic-bezier(.5,-.45,.3,1)";
const EASE = "cubic-bezier(.2,.7,.2,1)";
const GREY = "grayscale(1) contrast(1.08)";
const COLOR = "grayscale(0) contrast(1)";
const FLY_MS = 520;
const COLOR_MS = 420;
const BACK_MS = 300;

let current = null;

/** Öffnet src im Vollbild; from ist das Vorschaubild, aus dem es herauswächst; caption steht darunter. */
export function openLightbox({ src, caption, from }) {
  const doc = globalThis.document;
  if (!src || typeof doc?.body?.append !== "function") return;
  closeLightbox(true);
  const img = el("img", { class: "lightbox__img is-loading", src, alt: caption ?? "", referrerpolicy: "no-referrer" });
  const close = el("button", { class: "button button--icon lightbox__close", type: "button", "aria-label": "Bild schließen", onclick: () => closeLightbox() }, icon("close"));
  const host = el("dialog", { class: "lightbox", "aria-label": caption ?? "Abbildung" },
    el("figure", { class: "lightbox__fig" }, img, caption ? el("figcaption", { class: "lightbox__cap" }, caption) : null),
    close);
  // Esc, ein Klick aufs Bild oder daneben schließen; nur der Schließen-Knopf selbst hat seinen eigenen Handler.
  host.addEventListener("cancel", (event) => { event.preventDefault(); closeLightbox(); });
  // Esc gilt nur der Bildansicht; als erledigt markiert, verlässt die Folgenansicht darunter ihre Folge nicht.
  host.addEventListener("keydown", (event) => {
    if (event.key !== "Escape") return;
    event.preventDefault();
    closeLightbox();
  });
  host.addEventListener("click", (event) => { if (!close.contains(event.target)) closeLightbox(); });
  doc.body.append(host);
  host.showModal?.();
  close.focus();
  current = { host, img, from, closing: false };

  const state = current;
  const grow = () => {
    if (current !== state) return;
    img.classList.remove("is-loading");
    if (reducedMotion()) return;
    const start = flightFrom(img, from);
    if (start) {
      img.animate([{ transform: start, opacity: 1 }, { transform: "none", opacity: 1 }], { duration: FLY_MS, easing: ANTIC });
    } else {
      img.animate([{ transform: "scale(.94)", opacity: 0 }, { transform: "none", opacity: 1 }], { duration: FLY_MS, easing: ANTIC });
    }
    img.animate([{ filter: GREY }, { filter: GREY, offset: .55 }, { filter: COLOR }], { duration: FLY_MS + COLOR_MS, easing: EASE });
  };
  if (img.complete && img.naturalWidth > 0) grow();
  else {
    img.addEventListener("load", grow, { once: true });
    img.addEventListener("error", () => img.classList.remove("is-loading"), { once: true });
  }
}

/** Schließt die Bildansicht; now ohne Bewegung (z. B. beim Wechsel des Bereichs). */
export function closeLightbox(now = false) {
  if (!current || (current.closing && !now)) return;
  const state = current;
  state.closing = true;
  const finish = () => {
    if (current === state) current = null;
    if (state.host.open) state.host.close?.();
    state.host.remove();
    if (state.from?.isConnected) state.from.closest?.("button")?.focus?.({ preventScroll: true });
  };
  if (now || reducedMotion()) {
    finish();
    return;
  }
  state.host.classList.add("is-closing");
  const target = visible(state.from) ? flightFrom(state.img, state.from) : null;
  const back = state.img.animate(
    [{ transform: "none", filter: COLOR, opacity: 1 }, { transform: target ?? "scale(.94)", filter: GREY, opacity: target ? 1 : 0 }],
    { duration: BACK_MS, easing: "cubic-bezier(.5,0,.9,.4)", fill: "forwards" });
  back.finished.then(finish, finish);
}

/** Ob die Bildansicht offen ist. */
export const lightboxOpen = () => current !== null;

// Verschiebung und Maßstab, mit denen das große Bild genau auf dem Vorschaubild liegt.
function flightFrom(img, from) {
  const a = from?.getBoundingClientRect?.();
  const b = img.getBoundingClientRect();
  if (!a?.width || !b.width) return null;
  const scale = Math.max(a.width / b.width, a.height / b.height);
  const dx = a.left + a.width / 2 - (b.left + b.width / 2);
  const dy = a.top + a.height / 2 - (b.top + b.height / 2);
  return `translate(${dx}px, ${dy}px) scale(${scale})`;
}

function visible(node) {
  if (!node?.isConnected) return false;
  const r = node.getBoundingClientRect();
  return r.bottom > 0 && r.top < globalThis.innerHeight && r.width > 0;
}
