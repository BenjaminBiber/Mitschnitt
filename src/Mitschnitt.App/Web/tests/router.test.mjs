import { test } from "node:test";
import assert from "node:assert/strict";
import { parseRoute, buildRoute, createRouter, TABS, DEFAULT_TAB } from "../wwwroot/js/router.js";

test("Reiter entsprechen dem UI-Vertrag", () => {
  assert.deepEqual(TABS.map((t) => t.label), ["Übersicht", "Überblick", "Folgen", "Tipps", "Quellen", "Themen", "Projekte", "Verbrauch", "Einstellungen"]);
});

test("leerer oder unbekannter Hash führt zur Übersicht", () => {
  for (const hash of ["", "#", "#/", undefined, null, "#/gibtsnicht/3"]) {
    assert.deepEqual(parseRoute(hash), { tab: DEFAULT_TAB, params: [] });
  }
});

test("Reiter und Parameter werden zerlegt", () => {
  assert.deepEqual(parseRoute("#/episodes/12"), { tab: "episodes", params: ["12"] });
  assert.deepEqual(parseRoute("settings/claude"), { tab: "settings", params: ["claude"] });
  assert.deepEqual(parseRoute("#/projects/a%20b/"), { tab: "projects", params: ["a b"] });
});

test("buildRoute ist die Umkehrung von parseRoute", () => {
  const hash = buildRoute("projects", "a b", 7);
  assert.equal(hash, "#/projects/a%20b/7");
  assert.deepEqual(parseRoute(hash), { tab: "projects", params: ["a b", "7"] });
});

function fakeWindow(hash = "") {
  const listeners = [];
  const win = {
    location: {},
    addEventListener: (type, l) => { if (type === "hashchange") listeners.push(l); },
  };
  let current = hash;
  Object.defineProperty(win.location, "hash", {
    get: () => current,
    set: (value) => { current = value; listeners.forEach((l) => l()); },
  });
  return win;
}

test("Router meldet Start, Hashwechsel und navigate", () => {
  const win = fakeWindow("#/tips");
  const routes = [];
  const router = createRouter(win, (route) => routes.push(route));
  router.start();
  router.navigate("episodes/4");
  router.navigate("#/episodes/4");
  assert.deepEqual(routes, [
    { tab: "tips", params: [] },
    { tab: "episodes", params: ["4"] },
    { tab: "episodes", params: ["4"] },
  ]);
});
