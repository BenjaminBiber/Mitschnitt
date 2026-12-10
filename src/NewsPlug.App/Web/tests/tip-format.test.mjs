import { test } from "node:test";
import assert from "node:assert/strict";
import { canDeleteTip, tipStatusBadge, tipUrlError, withTip, withoutTip } from "../wwwroot/js/tip-format.js";

test("Adresse muss absolut und http(s) sein", () => {
  assert.equal(tipUrlError("https://example.com/tool"), null);
  assert.equal(tipUrlError("  http://example.com  "), null);
  assert.match(tipUrlError(""), /Adresse angeben/);
  for (const bad of ["example.com", "/relativ", "ftp://example.com", "javascript:alert(1)", "file:///C:/x"]) {
    assert.match(tipUrlError(bad), /http:\/\/ oder https:\/\//, bad);
  }
});

test("Zustand als Kennzeichen, nur offene löschbar", () => {
  assert.deepEqual(tipStatusBadge({ status: "OPEN" }), { label: "Offen", kind: "muted" });
  assert.equal(tipStatusBadge({ status: "TAKEN" }).label, "Übernommen");
  assert.equal(tipStatusBadge({ status: "REJECTED" }).label, "Abgelehnt");
  assert.equal(canDeleteTip({ status: "OPEN" }), true);
  assert.equal(canDeleteTip({ status: "REJECTED" }), false);
});

test("Liste pflegen", () => {
  const data = { items: [{ id: 1 }] };
  assert.deepEqual(withTip(data, { id: 2 }).items.map((t) => t.id), [2, 1]);
  assert.deepEqual(withoutTip(data, 1).items, []);
});
