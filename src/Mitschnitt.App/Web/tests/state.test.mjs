import { test } from "node:test";
import assert from "node:assert/strict";
import { createStore, idle, loadInto } from "../wwwroot/js/state.js";

test("set mischt und benachrichtigt Abonnenten", () => {
  const store = createStore({ a: 1 });
  const seen = [];
  const off = store.subscribe((s) => seen.push(s));
  store.set({ b: 2 });
  store.set((s) => ({ a: s.a + 1 }));
  off();
  store.set({ c: 3 });
  assert.deepEqual(seen, [{ a: 1, b: 2 }, { a: 2, b: 2 }]);
});

test("loadInto durchläuft loading und ready", async () => {
  const store = createStore({ list: idle() });
  const statuses = [];
  store.subscribe((s) => statuses.push(s.list.status));
  await loadInto(store, "list", async () => [1]);
  assert.deepEqual(statuses, ["loading", "ready"]);
  assert.deepEqual(store.get().list.data, [1]);
});

test("loadInto behält bei Fehler die alten Daten", async () => {
  const store = createStore({ list: { status: "ready", data: [1], error: null } });
  const result = await loadInto(store, "list", async () => { throw new Error("weg"); });
  assert.equal(result, null);
  assert.equal(store.get().list.status, "error");
  assert.equal(store.get().list.error.message, "weg");
  assert.deepEqual(store.get().list.data, [1]);
});
