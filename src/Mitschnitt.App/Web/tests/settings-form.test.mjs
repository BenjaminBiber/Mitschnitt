import { test } from "node:test";
import assert from "node:assert/strict";
import {
  SETTINGS_TABS, settingsTab, getPath, setPath, parseNumber, toggleDay, validateSettings, voiceOptions, tabOfPath, serverErrors, isDirty,
  secretStatusLabel, claudeCheckText,
} from "../wwwroot/js/settings-form.js";

// Defaults wie contracts/settings.schema.json.
const defaults = () => ({
  schemaVersion: 1, enabled: true, autostart: true, onboardingCompleted: false,
  schedule: { days: ["Tuesday", "Friday"], time: "06:00", leadMinutes: 60 },
  freshnessDays: 7, maxTopics: 6, showcaseSlots: 2, minScore: 60, maxDialogueSeconds: 360, maxClosingSeconds: 60, maxEpisodeChars: 6200,
  models: { prefilter: "haiku", webSearch: "sonnet", analyze: "sonnet", suggest: "sonnet", brief: "sonnet", script: "opus" },
  claude: { profile: "standard", executablePath: null },
  speech: { provider: "elevenlabs", voiceA: "a", voiceB: "b", style: "lively", windowsVoiceA: null, windowsVoiceB: null },
  outputFolder: null,
  limits: { elevenLabsCreditsPerMonth: 56000, xUsdPerMonth: 10, warnAtPercent: 80 },
  xApi: { maxPostsPerSource: 50, maxPostsPerRun: 200 },
});

test("Reiter wie contracts/ui-contract.md, Unbekanntes wird Allgemein", () => {
  assert.deepEqual(SETTINGS_TABS.map((t) => t.label), ["Allgemein", "Zeitplan", "Folge", "Claude", "Stimmen", "Zugänge", "Limits", "Über/Updates"]);
  assert.equal(settingsTab(["speech"]), "speech");
  assert.equal(settingsTab([]), "general");
  assert.equal(settingsTab(["quatsch"]), "general");
});

test("setPath ändert nur die Kopie", () => {
  const original = defaults();
  const changed = setPath(original, "schedule.time", "07:00");
  assert.equal(getPath(changed, "schedule.time"), "07:00");
  assert.equal(original.schedule.time, "06:00");
  assert.equal(changed.models, original.models);
  assert.equal(getPath({}, "a.b.c"), undefined);
});

test("parseNumber nimmt Zahlen, behält Ungültiges als Text", () => {
  assert.equal(parseNumber("12"), 12);
  assert.equal(parseNumber("10,5", { integer: false }), 10.5);
  assert.equal(parseNumber("1.5"), "1.5");
  assert.equal(parseNumber(""), "");
  assert.equal(parseNumber("abc"), "abc");
});

test("toggleDay hält die Wochenreihenfolge", () => {
  assert.deepEqual(toggleDay(["Friday"], "Monday", true), ["Monday", "Friday"]);
  assert.deepEqual(toggleDay(["Monday", "Friday"], "Monday", false), ["Friday"]);
  assert.deepEqual(toggleDay(["Friday"], "Friday", true), ["Friday"]);
});

test("Defaults sind gültig", () => {
  assert.deepEqual(validateSettings(defaults()), []);
});

test("Vorprüfung findet Fehler wie der SettingsValidator", () => {
  let s = defaults();
  s = setPath(s, "schedule.days", []);
  s = setPath(s, "schedule.time", "25:00");
  s = setPath(s, "maxTopics", 2);
  s = setPath(s, "showcaseSlots", 3);
  s = setPath(s, "limits.warnAtPercent", 0);
  s = setPath(s, "schedule.leadMinutes", "abc");
  s = setPath(s, "models.script", " ");
  s = setPath(s, "speech.voiceB", "");
  const paths = validateSettings(s).map((e) => e.path);
  assert.deepEqual(paths.sort(), ["limits.warnAtPercent", "models.script", "schedule.days", "schedule.leadMinutes", "schedule.time", "showcaseSlots", "speech.voiceB"].sort());
});

test("Windows-Stimme braucht keine ElevenLabs-Stimmen; X-Budget darf Kommazahl sein", () => {
  let s = setPath(defaults(), "speech.provider", "windows");
  s = setPath(s, "speech.voiceA", "");
  s = setPath(s, "limits.xUsdPerMonth", 2.5);
  assert.deepEqual(validateSettings(s), []);
});

test("Fehler verweisen auf den richtigen Reiter", () => {
  assert.equal(tabOfPath("schedule.days"), "schedule");
  assert.equal(tabOfPath("models.script"), "claude");
  assert.equal(tabOfPath("speech.voiceA"), "speech");
  assert.equal(tabOfPath("speech.style"), "episode");
  assert.equal(tabOfPath("xApi.maxPostsPerRun"), "limits");
  assert.equal(tabOfPath("outputFolder"), "general");
  assert.equal(tabOfPath("maxTopics"), "episode");
});

test("Meldungen des Hosts zeilenweise", () => {
  assert.deepEqual(serverErrors("Eins.\n Zwei. \n"), ["Eins.", "Zwei."]);
  assert.deepEqual(serverErrors(undefined), []);
});

test("isDirty vergleicht Inhalte", () => {
  assert.equal(isDirty(defaults(), defaults()), false);
  assert.equal(isDirty(defaults(), setPath(defaults(), "enabled", false)), true);
});

test("Schlüssel nur als hinterlegt ja/nein", () => {
  assert.deepEqual(secretStatusLabel({ isSet: true }), { label: "hinterlegt", kind: "accent" });
  assert.deepEqual(secretStatusLabel({ isSet: false }), { label: "nicht hinterlegt", kind: "muted" });
});

test("Ergebnis der Claude-Prüfung", () => {
  assert.deepEqual(claudeCheckText({ version: "2.1.3", kind: "Ok" }), { ok: true, text: "claude 2.1.3 ist bereit." });
  assert.equal(claudeCheckText({ kind: "Auth", message: "Nicht angemeldet" }).text, "Nicht angemeldet");
  assert.equal(claudeCheckText({ ok: false }).ok, false);
  assert.equal(claudeCheckText(null).ok, false);
});

test("voiceOptions: Stimmen des Kontos mit Details, unbekannte ID bleibt wählbar", () => {
  const voices = { items: [{ id: "a1", name: "Anna", details: "female · german" }, { id: "b2", name: "Zoe", details: null }] };
  assert.deepEqual(voiceOptions(voices, "b2"), [{ id: "a1", label: "Anna – female · german" }, { id: "b2", label: "Zoe" }]);
  assert.deepEqual(voiceOptions(voices, " x9 ")[0], { id: "x9", label: "Eigene Voice-ID (x9)" });
  assert.equal(voiceOptions(voices, "").length, 2);
  assert.deepEqual(voiceOptions(null, ""), []);
});
