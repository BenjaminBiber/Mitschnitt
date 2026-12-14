// Dialog zum Hinzufügen und Bearbeiten (contracts/ui-contract.md › Dialoge). Er lebt im <dialog id="dialog"> aus index.html,
// außerhalb der Ansichten: ein Neuzeichnen der Seite lässt Eingaben und Fokus im Dialog unberührt.
// Erscheinen und Verschwinden sind in css/dialog.css animiert; Esc, das Kreuz, „Abbrechen“ und ein Klick daneben schließen.
import { el, icon } from "./ui.js";
import { enhance } from "./motion.js";

const CLOSE_MS = 220;

/** Rückgabe von onSubmit für mehrstufige Dialoge: weder Fehler zeigen noch schließen (der Dialog hat sich selbst umgebaut). */
export const KEEP_OPEN = Symbol("keep-open");
const wired = new WeakSet();
let current = null; // { host, opener, returnFocus, timer, onEnd, closing }

const hostNode = () => globalThis.document?.getElementById?.("dialog") ?? null;

/** Feld im Dialog: Beschriftung über dem Eingabeelement, darunter ein optionaler Hinweis. */
export function dialogField(id, label, control, hint) {
  return el("label", { class: "field", for: id }, el("span", { class: "field__label" }, label), control, hint ? el("span", { class: "field__hint" }, hint) : null);
}

/**
 * Öffnet den Dialog. onSubmit(form) gibt bei Ablehnung die Meldung zurück (sie erscheint im Dialog, die Eingaben bleiben),
 * KEEP_OPEN für einen weiteren Schritt im selben Dialog, sonst nichts – dann schließt er sich. focus ist das Feld, das den Fokus bekommt; returnFocus ein Selektor für das Element,
 * das ihn nach dem Schließen bekommt (die Seite ist bis dahin meist neu gezeichnet). Gibt { form, close } zurück, ohne
 * Dialog-Element in der Seite null.
 * Für Anleitungen: footer ersetzt „Abbrechen“ und den Absende-Knopf durch eigene Knöpfe, variant hängt eine Klasse
 * dialog__box--<variant> an; ohne onSubmit bewirkt Absenden (z. B. Enter in einem Feld) nichts.
 * danger färbt den Absende-Knopf als Warnung; onClose läuft einmal, sobald dieser Dialog weg ist (auch wenn ein neuer ihn ersetzt).
 */
export function openDialog({ title, intro, body, submitIcon, submitLabel, onSubmit, focus, returnFocus, footer, variant, danger, onClose }) {
  const host = hostNode();
  if (!host) return null;
  finish(); // ein Dialog, der sich noch schließt, weicht sofort
  wire(host);

  const error = el("p", { class: "form-error", role: "alert", hidden: true });
  const submit = el("button", { class: `button${danger ? " button--danger" : ""}`, type: "submit" }, submitIcon ? icon(submitIcon) : null, submitLabel);
  let busy = false;
  const form = el("form", {
    class: `dialog__box${variant ? ` dialog__box--${variant}` : ""}`, novalidate: true,
    onsubmit: async (event) => {
      event?.preventDefault?.();
      if (busy || !onSubmit) return;
      busy = true;
      submit.disabled = true;
      let message;
      try {
        message = await onSubmit(form);
      } catch (failure) {
        message = failure?.message ?? String(failure);
      }
      busy = false;
      submit.disabled = false;
      if (current?.form !== form) return; // inzwischen geschlossen
      if (message === KEEP_OPEN) error.setAttribute("hidden", "");
      else if (message) showError(form, error, message);
      else closeDialog();
    },
  },
  el("header", { class: "dialog__head" },
    el("div", {}, el("h2", { id: "dialog-title" }, title)),
    el("button", { class: "dialog__close", type: "button", "aria-label": "Dialog schließen", onclick: closeDialog }, icon("close"))),
  el("div", { class: "dialog__body" }, intro ? el("p", { class: "muted" }, intro) : null, body, error),
  el("footer", { class: "dialog__foot" }, footer ?? [
    el("button", { class: "button button--secondary", type: "button", onclick: closeDialog }, "Abbrechen"),
    submit]));

  current = { host, form, opener: globalThis.document?.activeElement ?? null, returnFocus: returnFocus ?? null, timer: null, onEnd: null, closing: false, onClose };
  host.replaceChildren(form);
  if (!host.open) host.showModal?.();
  enhance(host);
  focus?.focus?.();
  focus?.select?.();
  return { form, close: closeDialog };
}

/**
 * Rückfrage im eigenen Dialog statt window.confirm(): Das WebView der Avalonia-Hülle auf dem Mac zeigt keine
 * JavaScript-Dialoge (kein WKUIDelegate), dort liefert confirm() sofort false und die Aktion fiele stumm aus.
 * Löst mit true auf, wenn der Nutzer bestätigt, sonst (Abbrechen, Esc, Kreuz, Hintergrund, ersetzt) mit false;
 * ohne Dialog-Element in der Seite sofort mit false.
 */
export function confirmDialog({ title, message, confirmLabel, confirmIcon, danger = false, returnFocus }) {
  return new Promise((resolve) => {
    let answered = false;
    const answer = (value) => {
      if (answered) return;
      answered = true;
      resolve(value);
    };
    const opened = openDialog({
      title, intro: message, submitIcon: confirmIcon, submitLabel: confirmLabel, danger, returnFocus,
      onSubmit: () => { answer(true); },
      onClose: () => answer(false),
    });
    if (!opened) answer(false);
  });
}

/** Schließt den Dialog mit Bewegung; ohne Bewegung (reduziert oder Fenster verdeckt) nach kurzer Frist. */
export function closeDialog() {
  if (!current || current.closing) return;
  const state = current;
  state.closing = true;
  state.onEnd = (event) => { if (event?.animationName === "dlg-out") finish(); };
  state.host.addEventListener?.("animationend", state.onEnd);
  state.host.classList?.add("is-closing");
  state.timer = setTimeout(finish, CLOSE_MS + 80);
}

/** Schließt sofort, z. B. beim Wechsel des Bereichs. */
export function dismissDialog() {
  finish();
}

/** Ob gerade ein Dialog offen ist. */
export const dialogOpen = () => current !== null;

function finish() {
  if (!current) return;
  const { host, timer, onEnd, opener, returnFocus, onClose } = current;
  current = null;
  onClose?.();
  clearTimeout(timer);
  if (onEnd) host.removeEventListener?.("animationend", onEnd);
  host.classList?.remove("is-closing");
  host.close?.();
  host.replaceChildren();
  const target = (returnFocus && globalThis.document?.querySelector?.(returnFocus)) || opener;
  if (target?.isConnected) target.focus?.({ preventScroll: true });
}

/** Meldung zeigen und den Dialog kurz rütteln; die Eingaben bleiben stehen. */
function showError(form, error, message) {
  error.removeAttribute("hidden");
  error.replaceChildren(icon("error_outline"), el("span", {}, message));
  form.classList?.remove("is-nudged");
  void form.offsetWidth;
  form.classList?.add("is-nudged");
}

/** Einmal je Dialog-Element: Esc läuft über die Schließbewegung, ein Klick auf den Hintergrund schließt. */
function wire(host) {
  if (wired.has(host)) return;
  wired.add(host);
  let downOnBackdrop = false;
  host.addEventListener?.("cancel", (event) => { event?.preventDefault?.(); closeDialog(); });
  // Nur wenn auch das Drücken auf dem Hintergrund begann: Text markieren und außerhalb loslassen schließt nicht.
  host.addEventListener?.("pointerdown", (event) => { downOnBackdrop = event?.target === host; });
  host.addEventListener?.("click", (event) => { if (event?.target === host && downOnBackdrop) closeDialog(); });
}
