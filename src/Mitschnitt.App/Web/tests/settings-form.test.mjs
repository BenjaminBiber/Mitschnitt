import { test } from "node:test";
import assert from "node:assert/strict";
import {
  SETTINGS_TABS, settingsTab, getPath, setPath, parseNumber, toggleDay, validateSettings, voiceOptions, tabOfPath, serverErrors, isDirty,
  secretStatusLabel, claudeCheckText, changedPaths, minutesText, startTime, nextRuns, tabSummary, telegramPlan,
} from "../wwwroot/js/settings-form.js";

// Defaults wie contracts/settings.schema.json.
const defaults = () => ({
  schemaVersion: 1, enabled: true, autostart: true, onboardingCompleted: false,
  schedule: { days: ["Tuesday", "Friday"], time: "06:00", leadMinutes: 60 },
  overview: { enabled: true, days: ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"], time: "05:00", maxClassificationsPerDay: 300, maxItems: 10 }, maxBriefs: 3,
  freshnessDays: 7, maxTopics: 6, showcaseSlots: 2, minScore: 60, maxDialogueSeconds: 360, maxClosingSeconds: 60, maxEpisodeChars: 6200,
  models: { prefilter: "haiku", webSearch: "sonnet", analyze: "sonnet", suggest: "sonnet", brief: "sonnet", script: "opus" },
  claude: { profile: "standard", executablePath: null },
  speech: { provider: "elevenlabs", voiceA: "a", voiceB: "b", style: "lively", windowsVoiceA: null, windowsVoiceB: null },
  outputFolder: null,
  limits: { elevenLabsCreditsPerMonth: 56000, xUsdPerMonth: 10, warnAtPercent: 80 },
  xApi: { maxPostsPerSource: 50, maxPostsPerRun: 200 },
});

test("Reiter wie contracts/ui-contract.md, Unbekanntes wird Allgemein", () => {
  assert.deepEqual(SETTINGS_TABS.map((t) => t.label), ["Allgemein", "Zeitplan", "Überblick", "Folge", "Claude", "Stimmen", "Zugänge", "Telegram", "Limits", "Über & Updates"]);
  assert.equal(settingsTab(["speech"]), "speech");
  assert.equal(settingsTab([]), "general");
  assert.equal(settingsTab(["quatsch"]), "general");
});

test("Telegram: Reiter, Kurzfassung, Vorprüfung und was ankommt", () => {
  assert.equal(tabOfPath("telegram.sendAudio"), "telegram");
  const d = defaults();
  assert.equal(tabSummary("telegram", d), "Nicht verbunden");
  d.telegram = { enabled: true, chatId: 42, chatName: "Ben", sendAudio: true, sendReport: false };
  assert.equal(tabSummary("telegram", d), "An · Ben");
  assert.deepEqual(validateSettings(d), []);
  d.telegram.sendAudio = false;
  assert.deepEqual(validateSettings(d), [{ path: "telegram.sendAudio", message: "Für Telegram muss Audio oder Bericht gewählt sein." }]);

  assert.deepEqual(telegramPlan(undefined), { connected: false, chat: "nicht verbunden", automatic: false, mode: "–", content: "Audio und Bericht" });
  assert.deepEqual(telegramPlan({ enabled: false, chatId: 42, chatName: " ", sendReport: false }),
    { connected: true, chat: "verbunden", automatic: false, mode: "nur auf Wunsch aus der Folge", content: "Audio (ohne Audio der Bericht)" });
  assert.equal(telegramPlan({ enabled: true, chatId: 1, sendAudio: false }).mode, "nach jedem Lauf");
  assert.equal(telegramPlan({ chatId: 1, sendAudio: false }).content, "Bericht zum Lesen");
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
  assert.equal(tabOfPath("speech.style"), "speech");
  assert.equal(tabOfPath("xApi.maxPostsPerRun"), "limits");
  assert.equal(tabOfPath("outputFolder"), "general");
  assert.equal(tabOfPath("materialMode"), "general");
  assert.equal(tabOfPath("cassette3d"), "general");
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

test("changedPaths nennt geänderte Blätter; Listen zählen als ein Wert", () => {
  const saved = defaults();
  assert.deepEqual(changedPaths(saved, structuredClone(saved)), []);
  const draft = { ...structuredClone(saved), maxTopics: 8, models: { ...saved.models, script: "sonnet" }, schedule: { ...saved.schedule, days: ["Monday"] } };
  assert.deepEqual(changedPaths(saved, draft).sort(), ["maxTopics", "models.script", "schedule.days"]);
  assert.deepEqual(changedPaths({ ...saved, outputFolder: null }, { ...saved, outputFolder: "C:\\Podcasts" }), ["outputFolder"]);
  assert.deepEqual(changedPaths(null, saved), []);
});

test("Startzeit, Minuten und nächste Läufe aus dem Zeitplan", () => {
  assert.equal(startTime({ time: "06:00", leadMinutes: 45 }), "05:15");
  assert.equal(startTime({ time: "00:30", leadMinutes: 60 }), "23:30");
  assert.equal(startTime({ time: "6 Uhr", leadMinutes: 0 }), null);
  assert.equal(minutesText(420), "7:00 min");
  assert.equal(minutesText(75), "1:15 min");
  // Montag, 14.12.2026, 08:00: Dienstag und Freitag kommen, der Montag ist schon vorbei.
  const now = new Date(2026, 11, 14, 8, 0);
  assert.deepEqual(nextRuns({ days: ["Monday", "Tuesday", "Friday"], time: "06:00" }, now, 3),
    [{ day: "Di", date: "15.12.", time: "06:00" }, { day: "Fr", date: "18.12.", time: "06:00" }, { day: "Mo", date: "21.12.", time: "06:00" }]);
  assert.deepEqual(nextRuns({ days: [], time: "06:00" }, now), []);
});

test("Kurzfassung je Bereich für die Navigation", () => {
  const d = defaults();
  assert.equal(tabSummary("general", d), "Aktiv · Autostart");
  assert.equal(tabSummary("schedule", d), "Di, Fr · 06:00");
  assert.equal(tabSummary("overview", d), "täglich · 05:00");
  assert.equal(tabSummary("overview", setPath(d, "overview.days", ["Monday"])), "Mo · 05:00");
  assert.equal(tabSummary("overview", setPath(d, "overview.enabled", false)), "Aus");
  assert.equal(tabOfPath("overview.time"), "overview");
  assert.deepEqual(validateSettings(setPath(setPath(d, "overview.days", []), "overview.maxItems", 99)).map((e) => e.path), ["overview.days", "overview.maxItems"]);
  assert.equal(tabSummary("episode", d), "6 Themen · ≤ 7:00 min");
  assert.equal(tabSummary("claude", d, { claudeOk: true }), "standard · geprüft");
  assert.equal(tabSummary("speech", d, { providerLabel: "ElevenLabs" }), "ElevenLabs · Lebhaft");
  assert.equal(tabSummary("access", d, { secrets: [{ isSet: true }, { isSet: false }] }), "1 von 2 hinterlegt");
  assert.equal(tabSummary("limits", d), "Warnung ab 80 %");
  assert.equal(tabSummary("about", null, { version: "1.3.0" }), "Version 1.3.0");
});
