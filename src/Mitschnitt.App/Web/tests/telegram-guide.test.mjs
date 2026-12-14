import { test } from "node:test";
import assert from "node:assert/strict";
import { FakeElement, installFakeDom } from "./fake-dom.mjs";

installFakeDom();

/** Dialog-Element aus index.html mit dem, was js/dialog.js braucht. */
class FakeDialog extends FakeElement {
  constructor() {
    super("dialog");
    this.open = false;
    this.classList = { add() {}, remove() {}, contains: () => false };
  }
  showModal() { this.open = true; }
  close() { this.open = false; }
}
const host = new FakeDialog();
globalThis.document.getElementById = (id) => (id === "dialog" ? host : null);

const { TELEGRAM_GUIDE_STEPS, looksLikeBotToken, guideStart, openTelegramGuide, describeProfile } = await import("../wwwroot/js/telegram-guide.js");
const { dismissDialog } = await import("../wwwroot/js/dialog.js");

const flush = () => new Promise((resolve) => setTimeout(resolve, 0));
const button = (text) => host.querySelectorAll("button").find((b) => b.textContent.includes(text));
const TOKEN = "123456789:AAH4kX9abcdefghijklmnopqrstuvwxyzQe7wZ";

function fakeApi({ token = false, connected = false, fail, profile = { changed: ["Name", "Beschreibung", "Bild"], notes: [] }, profileFail } = {}) {
  const calls = [];
  const state = { token, connected };
  return {
    calls,
    tokenSet: () => state.token,
    connection: () => ({ connected: state.connected, chat: state.connected ? "Ben" : "nicht verbunden" }),
    async saveToken(value) { calls.push(["saveToken", value]); if (fail) throw new Error(fail); state.token = true; },
    async setUpProfile() { calls.push(["setUpProfile"]); if (profileFail) throw new Error(profileFail); return profile; },
    async connect() { calls.push(["connect"]); if (fail) throw new Error(fail); state.connected = true; return { chatName: "Ben" }; },
  };
}

test("fünf Schritte vom BotFather bis zum verbundenen Chat, jeder mit Abbildung und Punkten", () => {
  assert.deepEqual(TELEGRAM_GUIDE_STEPS.map((s) => s.title), ["BotFather öffnen", "Bot anlegen", "Token kopieren", "Token hinterlegen", "Chat verbinden"]);
  for (const step of TELEGRAM_GUIDE_STEPS) {
    assert.ok(step.picture, step.id);
    assert.ok(step.points.length > 0, step.id);
  }
});

test("Token-Prüfung und Startschritt", () => {
  assert.equal(looksLikeBotToken(` ${TOKEN} `), true);
  assert.equal(looksLikeBotToken("123:abc"), false);
  assert.equal(looksLikeBotToken("AAH4kX9abcdefghijklmnopqrstuvwxyzQe7wZ"), false);
  assert.equal(guideStart({ tokenSet: false, connected: false }), 0);
  assert.equal(guideStart({ tokenSet: true, connected: false }), 4);
  assert.equal(guideStart({ tokenSet: true, connected: true }), 0);
});

test("Weiter, Zurück und die Schrittleiste blättern; Fertig schließt", async () => {
  const guide = openTelegramGuide(fakeApi());
  assert.equal(host.open, true);
  assert.match(host.textContent, /Telegram einrichten/);
  assert.match(host.textContent, /BotFather öffnen/);
  assert.match(host.textContent, /Schritt 1 von 5/);
  assert.ok(host.querySelector("svg"), "Abbildung");
  assert.equal(button("Zurück").disabled, true);
  // Eigene Fußleiste: kein Abbrechen, kein Absende-Knopf
  assert.equal(button("Abbrechen"), undefined);
  assert.equal(host.querySelectorAll("button").filter((b) => b.attributes.type === "submit").length, 0);

  button("Weiter").click();
  assert.match(host.textContent, /Bot anlegen/);
  assert.equal(guide.step(), 1);
  button("Zurück").click();
  assert.equal(guide.step(), 0);
  host.querySelectorAll("button").find((b) => b.attributes["aria-label"] === "Schritt 5: Chat verbinden").click();
  assert.match(host.textContent, /Schritt 5 von 5/);
  assert.match(button("Fertig").textContent, /Fertig/);
  button("Fertig").click();
  await new Promise((resolve) => setTimeout(resolve, 400));
  assert.equal(host.open, false);
});

test("Schritt 4 prüft und hinterlegt den Token, Absenden schließt den Dialog nicht", async () => {
  const api = fakeApi();
  openTelegramGuide(api, { start: 3 });
  const input = () => host.querySelector("input[id=guide-token]");
  input().value = "kein token";
  button("Hinterlegen").click();
  assert.match(host.textContent, /sieht nicht nach einem Bot-Token aus/);
  assert.deepEqual(api.calls, []);

  input().value = TOKEN;
  input().dispatch("keydown", { key: "Enter" });
  await flush();
  assert.deepEqual(api.calls, [["saveToken", TOKEN], ["setUpProfile"]]);
  assert.match(host.textContent, /Token hinterlegt\. Name, Beschreibung und Bild des Bots gesetzt\. Weiter zum letzten Schritt\./);
  assert.match(host.textContent, /Ein Token ist hinterlegt/);
  host.querySelector("form").dispatch("submit");
  assert.equal(host.open, true);
  dismissDialog();
});

test("Schritt 5 verbindet erst mit Token und meldet Erfolg oder Fehler", async () => {
  const without = fakeApi();
  openTelegramGuide(without, { start: 4 });
  assert.notEqual(button("Chat verbinden").attributes.disabled, undefined);
  assert.match(host.textContent, /Erst in Schritt 4 den Token hinterlegen/);
  dismissDialog();

  const failing = fakeApi({ token: true, fail: "Noch keine Nachricht an @bot." });
  openTelegramGuide(failing, { start: 4 });
  button("Chat verbinden").click();
  await flush();
  assert.match(host.textContent, /Nicht verbunden: Noch keine Nachricht an @bot\./);
  dismissDialog();

  const api = fakeApi({ token: true });
  openTelegramGuide(api, { start: 4 });
  button("Chat verbinden").click();
  await flush();
  assert.deepEqual(api.calls, [["connect"]]);
  assert.match(host.textContent, /Verbunden mit Ben – die Bestätigung ist in Telegram/);
  assert.ok(button("Neu verbinden"));
  dismissDialog();
});

test("Profil: Satz zu dem, was am Bot gesetzt wurde, und Fehler nach dem Hinterlegen", async () => {
  assert.equal(describeProfile(null), null);
  assert.equal(describeProfile({ changed: [], notes: [] }), null);
  assert.equal(describeProfile({ changed: ["Bild"], notes: [] }), "Bild des Bots gesetzt.");
  assert.equal(describeProfile({ changed: ["Name", "Bild"], notes: ["Beschreibung nicht gesetzt: Telegram bremst gerade"] }),
    "Name und Bild des Bots gesetzt. Beschreibung nicht gesetzt: Telegram bremst gerade.");

  const api = fakeApi({ profileFail: "Telegram lehnt den Bot-Token ab." });
  openTelegramGuide(api, { start: 3 });
  host.querySelector("input[id=guide-token]").value = TOKEN;
  button("Hinterlegen").click();
  await flush();
  assert.match(host.textContent, /Token hinterlegt, aber Telegram meldet: Telegram lehnt den Bot-Token ab\./);
  dismissDialog();
});
