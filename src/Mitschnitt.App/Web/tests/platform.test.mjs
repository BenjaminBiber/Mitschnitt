import { test } from "node:test";
import assert from "node:assert/strict";
import { platformOf, systemTexts } from "../wwwroot/js/platform.js";

test("Plattform aus app.version; ohne Angabe gilt Windows", () => {
  assert.equal(platformOf({ status: "ready", data: { version: "1.0.0", platform: "macos" } }), "macos");
  assert.equal(platformOf({ status: "ready", data: { version: "1.0.0", platform: "windows" } }), "windows");
  assert.equal(platformOf({ status: "ready", data: { version: "1.0.0" } }), "windows");
  assert.equal(platformOf({ platform: "macos" }), "macos");
  assert.equal(platformOf(undefined), "windows");
});

test("Windows behält die bisherigen Beschriftungen", () => {
  const texts = systemTexts("windows");
  assert.equal(texts.autostart, "Mit Windows starten");
  assert.equal(texts.fallbackProvider, "Windows-Stimme");
  assert.equal(texts.hasSystemVoice, true);
});

test("macOS hat keine Ersatzstimme und nennt Windows nirgends", () => {
  const texts = systemTexts("macos");
  assert.equal(texts.hasSystemVoice, false);
  for (const value of Object.values(texts)) {
    if (typeof value === "string") assert.doesNotMatch(value, /Windows/);
  }
});
