import { test } from "node:test";
import assert from "node:assert/strict";
import {
  ONBOARDING_STEPS, checkView, completePayload, initialWizard, selectedCount, sourceRows, sourceTypeLabel, stepGate, stepLabel,
} from "../wwwroot/js/onboarding-format.js";

const state = { completed: false, minInterests: 3, selectedInterests: 1, claudeProfile: "privat", sources: [], projects: 0, speechProvider: "elevenlabs", elevenLabsConfigured: false, outputFolder: null };
const interests = (selected) => ({ items: [true, true, true, false].map((on, i) => ({ id: i + 1, selected: i < selected && on })) });

test("Schritte in Vertragsreihenfolge", () => {
  assert.deepEqual(ONBOARDING_STEPS.map((s) => s.id), ["claude", "interests", "sources", "projects", "speech", "output"]);
  assert.equal(stepLabel(1), "Schritt 2 von 6 · Themen");
  assert.equal(stepLabel(9), "");
});

test("Anfangszustand übernimmt Konto und nimmt ohne Schlüssel die Windows-Stimme", () => {
  assert.deepEqual(initialWizard(state), { step: 0, profile: "privat", check: null, checking: false, speechProvider: "windows", outputFolder: null, busy: false, error: null });
  assert.equal(initialWizard({ ...state, elevenLabsConfigured: true }).speechProvider, "elevenlabs");
  assert.equal(initialWizard(null).profile, "standard");
});

test("Claude-Schritt erst nach erfolgreicher Prüfung des gewählten Kontos", () => {
  const wizard = initialWizard(state);
  assert.equal(stepGate("claude", { wizard }).ok, false);
  assert.match(stepGate("claude", { wizard: { ...wizard, checking: true } }).reason, /läuft/);
  assert.match(stepGate("claude", { wizard: { ...wizard, check: { ok: false, profile: "privat" } } }).reason, /fehlgeschlagen/);
  assert.equal(stepGate("claude", { wizard: { ...wizard, check: { ok: true, profile: "standard" } } }).ok, false, "anderes Konto geprüft");
  assert.equal(stepGate("claude", { wizard: { ...wizard, check: { ok: true, profile: "privat" } } }).ok, true);
});

test("Themen-Schritt verlangt mindestens 3 ausgewählte Themen", () => {
  assert.equal(selectedCount(interests(2), state), 2);
  assert.equal(selectedCount(null, state), 1);
  assert.equal(stepGate("interests", { interests: interests(2), state }).reason, "Noch 1 Thema auswählen (mindestens 3).");
  assert.equal(stepGate("interests", { interests: null, state }).reason, "Noch 2 Themen auswählen (mindestens 3).");
  assert.equal(stepGate("interests", { interests: interests(3), state }).ok, true);
});

test("Quellen-Schritt wartet auf die Vorschläge und auf das Eintragen", () => {
  const wizard = initialWizard(state);
  assert.equal(stepGate("sources", { wizard, suggestions: { status: "loading", data: null } }).reason, "Vorschläge werden geladen …");
  assert.equal(stepGate("sources", { wizard, suggestions: { status: "loading", data: { items: [] } } }).ok, true);
  assert.equal(stepGate("sources", { wizard, suggestions: { status: "error", data: null } }).ok, true, "ohne Vorschläge geht es trotzdem weiter");
  assert.equal(stepGate("sources", { wizard: { ...wizard, busy: true } }).reason, "Quellen werden eingetragen …");
});

test("Stimmen-Schritt: ElevenLabs nur mit Schlüssel, Windows immer", () => {
  const wizard = { ...initialWizard(state), speechProvider: "elevenlabs" };
  assert.equal(stepGate("speech", { wizard, state }).ok, false);
  assert.equal(stepGate("speech", { wizard, state, elevenLabsKey: "   " }).ok, false);
  assert.equal(stepGate("speech", { wizard, state, elevenLabsKey: "sk-1" }).ok, true);
  assert.equal(stepGate("speech", { wizard, state: { ...state, elevenLabsConfigured: true } }).ok, true);
  assert.equal(stepGate("speech", { wizard: { ...wizard, speechProvider: "windows" }, state }).ok, true);
  for (const id of ["sources", "projects", "output"]) assert.equal(stepGate(id, {}).ok, true);
});

test("Prüfergebnis mit Anleitung nur im Fehlerfall", () => {
  assert.equal(checkView(null), null);
  assert.deepEqual(checkView({ ok: true, message: "Claude 2.1 antwortet.", hint: "x", detail: "y" }), { kind: "ok", title: "Claude 2.1 antwortet.", hint: null, detail: null });
  assert.deepEqual(checkView({ ok: false, message: "Nicht angemeldet.", hint: "/login", detail: "401" }), { kind: "error", title: "Nicht angemeldet.", hint: "/login", detail: "401" });
  assert.equal(checkView({ ok: false }).title, "Claude ist nicht nutzbar.");
});

test("Quellenübersicht mit lesbaren Typen", () => {
  assert.equal(sourceTypeLabel("HN_STORIES"), "Hacker News");
  assert.equal(sourceTypeLabel("NEU"), "NEU");
  assert.deepEqual(sourceRows({ sources: [{ type: "FEED", total: 3, enabled: 2, labels: ["A", "B"] }, { type: "REDDIT", total: 1, enabled: 1, labels: ["r/LocalLLaMA"] }] }), [
    { label: "Feeds", text: "2 von 3 aktiv", names: ["A", "B"] },
    { label: "Reddit", text: "1 aktiv", names: ["r/LocalLLaMA"] },
  ]);
  assert.deepEqual(sourceRows(null), []);
});

test("Abschluss sendet den Schlüssel nur für ElevenLabs", () => {
  const wizard = { ...initialWizard(state), outputFolder: "D:\\Podcasts" };
  assert.deepEqual(completePayload(wizard, "sk-1"), { claudeProfile: "privat", speechProvider: "windows", elevenLabsKey: null, outputFolder: "D:\\Podcasts" });
  assert.equal(completePayload({ ...wizard, speechProvider: "elevenlabs" }, " sk-1 ").elevenLabsKey, "sk-1");
  assert.equal(completePayload({ ...wizard, speechProvider: "elevenlabs" }, "").elevenLabsKey, null);
});

test("Stimmen-Schritt nennt auf dem Mac „Ohne Stimme“ statt der Windows-Stimme", () => {
  const input = { wizard: { speechProvider: "elevenlabs" }, state: { elevenLabsConfigured: false }, elevenLabsKey: "" };
  assert.match(stepGate("speech", input).reason, /Windows-Stimme/);
  assert.match(stepGate("speech", { ...input, platform: "macos" }).reason, /Ohne Stimme/);
});
