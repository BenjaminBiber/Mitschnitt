import { test } from "node:test";
import assert from "node:assert/strict";
import { FakeElement, installFakeDom } from "./fake-dom.mjs";

installFakeDom();

/** Dialog-Element aus index.html mit dem, was js/dialog.js davon braucht. */
class FakeDialog extends FakeElement {
  constructor() {
    super("dialog");
    this.open = false;
    const names = new Set();
    this.classList = { add: (name) => names.add(name), remove: (name) => names.delete(name), contains: (name) => names.has(name) };
  }
  showModal() { this.open = true; }
  close() { this.open = false; }
}
let host = new FakeDialog();
globalThis.document.getElementById = (id) => (id === "dialog" ? host : null);

const { closeDialog, confirmDialog, dialogField, dialogOpen, dismissDialog, openDialog } = await import("../wwwroot/js/dialog.js");
const { el } = await import("../wwwroot/js/ui.js");

const spec = (extra = {}) => ({ title: "Tipp einreichen", intro: "Hinweis", body: [dialogField("x", "Adresse", el("input", { id: "x" }), "klein")],
  submitIcon: "add", submitLabel: "Einreichen", onSubmit: () => null, ...extra });
const submit = () => host.querySelector("form").listeners.submit[0]({ preventDefault() {} });

test("Dialog öffnet modal mit Titel, Hinweis, Feld und beiden Knöpfen", () => {
  let focused = 0;
  const dialog = openDialog(spec({ focus: { focus: () => { focused += 1; } } }));
  assert.equal(host.open, true);
  assert.equal(dialogOpen(), true);
  assert.equal(focused, 1);
  assert.match(host.textContent, /^Tipp einreichen/);
  assert.match(host.textContent, /HinweisAdresseklein/);
  assert.equal(host.querySelector("h2").attributes.id, "dialog-title");
  assert.deepEqual(host.querySelectorAll("button").map((b) => b.attributes.type), ["button", "button", "submit"]);
  assert.equal(host.querySelector("p[role=alert]").attributes.hidden, "");
  assert.equal(dialog.form, host.querySelector("form"));
  dismissDialog();
  assert.equal(dialogOpen(), false);
});

test("Ablehnung bleibt mit Meldung im Dialog, Erfolg schließt mit Bewegung, Ausnahmen werden zur Meldung", async () => {
  let answer = "Das geht nicht.";
  openDialog(spec({ onSubmit: async () => { if (answer instanceof Error) throw answer; return answer; } }));
  await submit();
  const error = host.querySelector("p[role=alert]");
  assert.equal(error.attributes.hidden, undefined);
  assert.match(error.textContent, /Das geht nicht\./);
  assert.equal(host.open, true);
  assert.equal(host.classList.contains("is-closing"), false);

  answer = new Error("Brücke weg");
  await submit();
  assert.match(error.textContent, /Brücke weg/);

  answer = null;
  await submit();
  assert.ok(host.classList.contains("is-closing"));
  assert.equal(host.open, true);
  // Ohne Bewegung (hier: kein animationend) schließt die Frist.
  await new Promise((resolve) => setTimeout(resolve, 350));
  assert.equal(host.open, false);
  assert.equal(host.classList.contains("is-closing"), false);
  assert.equal(host.querySelector("form"), null);
  assert.equal(dialogOpen(), false);
});

test("Esc, Kreuz, Abbrechen und ein Klick auf den Hintergrund schließen; ein Klick im Dialog nicht", () => {
  const closes = () => { const closing = host.classList.contains("is-closing"); dismissDialog(); return closing; };

  openDialog(spec());
  let prevented = false;
  host.dispatch("cancel", { preventDefault: () => { prevented = true; } });
  assert.ok(prevented);
  assert.ok(closes());

  openDialog(spec());
  assert.equal(host.querySelectorAll("button")[0].attributes["aria-label"], "Dialog schließen");
  host.querySelectorAll("button")[0].click();
  assert.ok(closes());

  openDialog(spec());
  host.querySelectorAll("button")[1].click();
  assert.ok(closes());

  openDialog(spec());
  host.dispatch("pointerdown", { target: host });
  host.dispatch("click", { target: host });
  assert.ok(closes());

  // Drücken im Dialog (Text markieren) und Loslassen auf dem Hintergrund schließt nicht.
  openDialog(spec());
  host.dispatch("pointerdown", { target: host.querySelector("input") });
  host.dispatch("click", { target: host });
  assert.equal(closes(), false);
});

test("Ein neuer Dialog ersetzt einen, der sich noch schließt; das „animationend“ des Schließens beendet ihn", () => {
  openDialog(spec());
  closeDialog();
  openDialog(spec({ title: "Zweiter" }));
  assert.equal(host.classList.contains("is-closing"), false);
  assert.match(host.textContent, /Zweiter/);
  closeDialog();
  host.dispatch("animationend", { animationName: "dlg-in" });
  assert.equal(host.open, true);
  host.dispatch("animationend", { animationName: "dlg-out" });
  assert.equal(host.open, false);
});

test("Rückfrage: Bestätigen gibt true, Abbrechen, Esc und ein neuer Dialog geben false", async () => {
  const asked = confirmDialog({ title: "Quelle sperren", message: "„r/x“ sperren?", confirmLabel: "Sperren", confirmIcon: "block", danger: true });
  assert.equal(host.open, true);
  assert.match(host.textContent, /„r\/x“ sperren\?/);
  const confirm = host.querySelectorAll("button").find((b) => b.attributes.type === "submit");
  assert.match(confirm.attributes.class, /button--danger/);
  assert.match(confirm.textContent, /Sperren/);
  await submit();
  assert.equal(await asked, true);
  dismissDialog();

  const cancelled = confirmDialog({ title: "Löschen", message: "Weg?", confirmLabel: "Löschen" });
  host.querySelectorAll("button")[1].click(); // Abbrechen
  dismissDialog();
  assert.equal(await cancelled, false);

  const escaped = confirmDialog({ title: "Löschen", message: "Weg?", confirmLabel: "Löschen" });
  host.dispatch("cancel", { preventDefault() {} });
  dismissDialog();
  assert.equal(await escaped, false);

  const replaced = confirmDialog({ title: "Löschen", message: "Weg?", confirmLabel: "Löschen" });
  openDialog(spec());
  assert.equal(await replaced, false);
  dismissDialog();
});

test("Ohne Dialog-Element in der Seite passiert nichts", () => {
  host = null;
  assert.equal(openDialog(spec()), null);
  assert.equal(dialogOpen(), false);
  return confirmDialog({ title: "t", message: "m", confirmLabel: "ok" }).then((answer) => assert.equal(answer, false));
});
