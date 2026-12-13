import { test } from "node:test";
import assert from "node:assert/strict";
import { installFakeDom } from "./fake-dom.mjs";

installFakeDom();
const { settingsView } = await import("../wwwroot/js/views/settings.js");
const { createStore, idle } = await import("../wwwroot/js/state.js");
const { BridgeError } = await import("../wwwroot/js/bridge.js");
const { SETTINGS_TABS } = await import("../wwwroot/js/settings-form.js");

const SETTINGS = {
  schemaVersion: 1, enabled: true, autostart: true, onboardingCompleted: true,
  schedule: { days: ["Tuesday", "Friday"], time: "06:00", leadMinutes: 60 },
  freshnessDays: 7, maxTopics: 6, showcaseSlots: 2, minScore: 60, maxDialogueSeconds: 360, maxClosingSeconds: 60, maxEpisodeChars: 6200,
  models: { prefilter: "haiku", webSearch: "sonnet", analyze: "sonnet", suggest: "sonnet", brief: "sonnet", script: "opus" },
  claude: { profile: "standard", executablePath: null },
  speech: { provider: "elevenlabs", voiceA: "a", voiceB: "b", style: "lively", windowsVoiceA: null, windowsVoiceB: null },
  outputFolder: null,
  limits: { elevenLabsCreditsPerMonth: 56000, xUsdPerMonth: 10, warnAtPercent: 80 },
  xApi: { maxPostsPerSource: 50, maxPostsPerRun: 200 },
};
const SECRETS = { items: [
  { service: "elevenlabs", label: "ElevenLabs API-Schlüssel", hint: "Für die Stimmen", isSet: true },
  { service: "x", label: "X Bearer-Token", hint: "Für X", isSet: false },
] };

/** Bridge, die Anfragen mitschreibt und aus handlers beantwortet (Funktion oder Wert; Error wird geworfen). */
function fakeBridge(handlers = {}) {
  const requests = [];
  return {
    requests,
    async request(type, payload) {
      requests.push({ type, payload });
      const handler = handlers[type];
      const result = typeof handler === "function" ? handler(payload) : handler;
      if (result instanceof Error) throw result;
      return structuredClone(result ?? null);
    },
  };
}

function setup(tab, handlers) {
  const bridge = fakeBridge({ "settings.get": SETTINGS, "secrets.status": SECRETS, "pronunciations.list": { items: [] }, ...handlers });
  const store = createStore({
    route: { tab: "settings", params: tab ? [tab] : [] }, version: { status: "ready", data: { version: "1.2.3" }, error: null },
    settings: idle(), secrets: idle(), pronunciations: idle(),
  });
  const ctx = { bridge, store, actions: { loadUpdate() {}, checkUpdate() {}, installUpdate() {} } };
  return { bridge, store, ctx, render: () => settingsView.render(store.get(), ctx) };
}

const flush = () => new Promise((resolve) => setTimeout(resolve, 0));
const byId = (node, id) => node.querySelector(`input[id=${id}]`);
const types = (bridge) => bridge.requests.map((r) => r.type);

test("alle acht Reiter lassen sich zeichnen und sind verlinkt", async () => {
  for (const tab of SETTINGS_TABS) {
    const { ctx, store, render } = setup(tab.id);
    settingsView.enter(ctx, store.get().route);
    await flush();
    const node = render();
    const links = node.querySelectorAll("a").map((a) => a.attributes.href);
    assert.ok(SETTINGS_TABS.every((t) => links.includes(`#/settings/${t.id}`)), tab.id);
    assert.equal(node.querySelector("a[aria-current=page]").textContent, tab.label);
  }
});

test("Allgemein: Entwurf ändern zeichnet nicht neu, Speichern schickt den Entwurf", async () => {
  const { bridge, store, ctx, render } = setup("general", { "settings.save": (payload) => ({ ...payload, onboardingCompleted: true }) });
  settingsView.enter(ctx, store.get().route);
  await flush();
  const node = render();
  const keys = settingsView.keys(store.get().route);
  const before = keys.map((k) => store.get()[k]);

  byId(node, "set-enabled").dispatch("change", { target: { checked: false } });
  byId(node, "set-outputFolder").dispatch("input", { target: { value: "C:\\Podcasts" } });
  assert.deepEqual(keys.map((k) => store.get()[k]), before);

  node.querySelector("form").dispatch("submit");
  await flush();
  const save = bridge.requests.find((r) => r.type === "settings.save");
  assert.equal(save.payload.enabled, false);
  assert.equal(save.payload.outputFolder, "C:\\Podcasts");
  assert.equal(store.get().settings.data.enabled, false);
  assert.match(render().textContent, /Gespeichert/);
});

test("Vorprüfung verhindert Speichern und verlinkt den Reiter", async () => {
  const { bridge, store, ctx, render } = setup("episode");
  settingsView.enter(ctx, store.get().route);
  await flush();
  const node = render();
  byId(node, "set-showcaseSlots").dispatch("input", { target: { value: "9" } });
  node.querySelector("form").dispatch("submit");
  await flush();

  assert.ok(!types(bridge).includes("settings.save"));
  const text = render().textContent;
  assert.match(text, /Nicht gespeichert/);
  assert.match(text, /Projekt-Plätze/);
  assert.equal(byId(render(), "set-showcaseSlots").attributes["aria-invalid"], "true");
});

test("Wochentage und Uhrzeit im Zeitplan", async () => {
  const { bridge, store, ctx, render } = setup("schedule", { "settings.save": (payload) => payload });
  settingsView.enter(ctx, store.get().route);
  await flush();
  const node = render();
  node.querySelector("input[value=Monday]").dispatch("change", { target: { checked: true } });
  node.querySelector("input[value=Friday]").dispatch("change", { target: { checked: false } });
  byId(node, "set-schedule-time").dispatch("input", { target: { value: "07:15" } });
  node.querySelector("form").dispatch("submit");
  await flush();

  const save = bridge.requests.find((r) => r.type === "settings.save");
  assert.deepEqual(save.payload.schedule.days, ["Monday", "Tuesday"]);
  assert.equal(save.payload.schedule.time, "07:15");
});

test("Meldungen des Hosts bei VALIDATION erscheinen zeilenweise", async () => {
  const { store, ctx, render } = setup("general", {
    "settings.save": () => new BridgeError("VALIDATION", "Der Ausgabeordner existiert nicht.\nNoch etwas."),
  });
  settingsView.enter(ctx, store.get().route);
  await flush();
  render().querySelector("form").dispatch("submit");
  await flush();

  const items = render().querySelectorAll("li").map((li) => li.textContent);
  assert.deepEqual(items, ["Der Ausgabeordner existiert nicht.", "Noch etwas."]);
});

test("ungespeicherter Entwurf bleibt beim Reiterwechsel erhalten", async () => {
  const { bridge, store, ctx, render } = setup("general");
  settingsView.enter(ctx, store.get().route);
  await flush();
  byId(render(), "set-autostart").dispatch("change", { target: { checked: false } });

  store.set({ route: { tab: "settings", params: ["limits"] } });
  settingsView.enter(ctx, store.get().route);
  await flush();

  assert.equal(types(bridge).filter((t) => t === "settings.get").length, 1);
  assert.equal(store.get().settingsDraft.autostart, false);
});

test("Zugänge zeigen nur hinterlegt ja/nein; der Wert geht nur Richtung App", async () => {
  const { bridge, store, ctx, render } = setup("access", {
    "secrets.set": (payload) => ({ ...SECRETS.items[1], isSet: payload.value.length > 0 }),
  });
  settingsView.enter(ctx, store.get().route);
  await flush();
  const node = render();
  assert.match(node.textContent, /nicht hinterlegt/);
  assert.match(node.textContent, /Entfernen/);
  const input = byId(node, "secret-x");
  assert.equal(input.attributes.type, "password");

  input.value = "geheimer-token";
  node.querySelectorAll("form")[1].dispatch("submit");
  await flush();

  assert.deepEqual(bridge.requests.find((r) => r.type === "secrets.set").payload, { service: "x", value: "geheimer-token" });
  assert.equal(input.value, "");
  const after = render();
  assert.doesNotMatch(after.textContent, /geheimer-token/);
  assert.equal(after.querySelectorAll("input").every((i) => i.attributes.value === undefined), true);
  assert.match(after.textContent, /X Bearer-Token ist hinterlegt/);
});

test("Stimmen: Probe mit ungespeicherten Stimmen und Aussprache hinzufügen", async () => {
  const pronunciations = [];
  const { bridge, store, ctx, render } = setup("speech", {
    "speech.preview": { audioUrl: "https://media.mitschnitt.invalid/preview/probe-1.mp3", provider: "elevenlabs", credits: 42 },
    "pronunciations.list": () => ({ items: pronunciations }),
    "pronunciations.add": (payload) => { pronunciations.push({ id: 1, enabled: true, ...payload }); return pronunciations[0]; },
  });
  settingsView.enter(ctx, store.get().route);
  await flush();
  let node = render();
  byId(node, "set-speech-voiceA").dispatch("input", { target: { value: "neue-stimme" } });
  node.querySelectorAll("form")[1].dispatch("submit");
  await flush();

  const preview = bridge.requests.find((r) => r.type === "speech.preview").payload;
  assert.equal(preview.speech.voiceA, "neue-stimme");
  assert.match(preview.text, /Hörprobe/);
  node = render();
  assert.equal(node.querySelector("audio").attributes.src, "https://media.mitschnitt.invalid/preview/probe-1.mp3");
  assert.match(node.textContent, /42 ElevenLabs-Credits/);

  const [term, spoken] = node.querySelectorAll("input").filter((i) => i.attributes.placeholder?.startsWith("z. B."));
  term.value = "Claude";
  spoken.value = "Klohd";
  node.querySelectorAll("button").find((b) => b.textContent.includes("Hinzufügen")).click();
  await flush();
  await flush();

  assert.deepEqual(bridge.requests.find((r) => r.type === "pronunciations.add").payload, { term: "Claude", spoken: "Klohd" });
  assert.equal(byId(render(), "set-speech-voiceA").attributes.value, "neue-stimme");
  assert.ok(render().querySelectorAll("input").some((i) => i.attributes.value === "Klohd"));
});

test("Claude-Prüfung zeigt das Ergebnis", async () => {
  const { store, ctx, render } = setup("claude", {
    "claude.profiles": { items: [{ name: "Standard" }, { name: "arbeit" }] },
    "claude.check": { version: "2.1.5", kind: "Ok", message: null },
  });
  settingsView.enter(ctx, store.get().route);
  await flush();
  let node = render();
  assert.deepEqual(node.querySelectorAll("option").map((o) => o.attributes.value).slice(0, 2), ["Standard", "arbeit"]);
  node.querySelectorAll("button").find((b) => b.textContent.includes("Prüfen")).click();
  await flush();
  node = render();
  assert.match(node.textContent, /claude 2\.1\.5 ist bereit/);
});

test("Fehler beim Laden mit „Erneut versuchen“", async () => {
  const { bridge, store, ctx, render } = setup("general", { "settings.get": () => new BridgeError("INTERNAL", "kaputt") });
  settingsView.enter(ctx, store.get().route);
  await flush();
  const node = render();
  assert.match(node.textContent, /Einstellungen nicht verfügbar: kaputt/);
  node.querySelector("button").click();
  assert.equal(types(bridge).filter((t) => t === "settings.get").length, 2);
});
