import { test } from "node:test";
import assert from "node:assert/strict";

const { GLYPHS, circleSegs, rectSegs, textSegs, textWidth } = await import("../wwwroot/js/stroke-font.js");

test("Zeichensatz: jeder Linienzug besteht aus Ziffernpaaren im Raster 4 × 6", () => {
  for (const [ch, strokes] of Object.entries(GLYPHS)) {
    for (const stroke of strokes.split(" ")) {
      assert.match(stroke, /^(?:[0-4][0-6]){2,}$/, `Zeichen ${ch}`);
    }
  }
  // alles, was auf Kassette und Spieler steht
  for (const ch of "ABAND NR.MITSCHNITTFOLGEKURZFLAUTEOHNE TON0123456789:·–CSTEREO1,25×") if (ch !== " ") assert.ok(GLYPHS[ch], `Zeichen ${ch} fehlt`);
});

test("Text: Strecken in Versalhöhe, Ausrichtung an x = 0", () => {
  assert.deepEqual(textSegs("L", 6), [[0, 6, 0, 0], [0, 0, 4, 0]]);
  assert.deepEqual(textSegs("l", 12), [[0, 12, 0, 0], [0, 0, 8, 0]]);
  assert.equal(textWidth("LL", 6), 9.7);
  assert.equal(textWidth("", 6), 0);
  const right = textSegs("LL", 6, "right"), center = textSegs("LL", 6, "center");
  assert.ok(Math.abs(Math.max(...right.flatMap(([x1, , x2]) => [x1, x2]))) < 1e-9);
  assert.ok(Math.abs(Math.min(...center.flatMap(([x1, , x2]) => [x1, x2])) + 4.85) < 1e-9);
  assert.deepEqual(textSegs("?", 6), []);
  assert.equal(textSegs("A B", 6).length, textSegs("A", 6).length + textSegs("B", 6).length);
});

test("Kreis und Rechteck als geschlossene Streckenzüge", () => {
  const circle = circleSegs(1, 2, 5, 3, 8);
  assert.equal(circle.length, 8 * 6);
  for (let i = 0; i < circle.length; i += 3) {
    assert.ok(Math.abs(Math.hypot(circle[i] - 1, circle[i + 1] - 2) - 5) < 1e-9);
    assert.equal(circle[i + 2], 3);
  }
  assert.deepEqual(circle.slice(-3).map((n) => Math.round(n * 1e9) / 1e9), circle.slice(0, 3));
  assert.deepEqual(rectSegs(0, 0, 2, 1, 7), [0, 0, 7, 2, 0, 7, 2, 0, 7, 2, 1, 7, 2, 1, 7, 0, 1, 7, 0, 1, 7, 0, 0, 7]);
});
