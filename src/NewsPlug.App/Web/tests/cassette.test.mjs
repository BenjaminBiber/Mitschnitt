import { test } from "node:test";
import assert from "node:assert/strict";
import { installFakeDom } from "./fake-dom.mjs";

installFakeDom();
const { GEO, barcodeBars, buildCassette, cassetteInfo, formatClock, packRadius, setSpin, setTape, tapeNumber, tapePath } = await import("../wwwroot/js/cassette.js");

test("Bandnummer und Uhr", () => {
  assert.equal(tapeNumber(9), "009");
  assert.equal(tapeNumber(1234), "1234");
  assert.equal(tapeNumber(null), "000");
  assert.equal(tapeNumber(undefined), "000");
  assert.equal(formatClock(372), "06:12");
  assert.equal(formatClock(3725.9), "62:05");
  assert.equal(formatClock(NaN), "00:00");
  assert.equal(formatClock(-3), "00:00");
});

test("Beschriftung aus der Folge", () => {
  const info = cassetteInfo({ id: 9, kind: "FULL", isNothing: false, createdAt: "2026-12-08T05:00:00Z", durationSeconds: 372 }, { timeZone: "UTC" });
  assert.deepEqual(info, { no: "009", category: "FOLGE", date: "08.12.2026", year: "2026", length: "06:12 MIN · NORMAL", type: "C–7" });
  assert.equal(cassetteInfo({ id: 3, kind: "SHORT", durationSeconds: 60 }).category, "KURZ");
  const nothing = cassetteInfo({ id: 4, isNothing: true, createdAt: "kaputt", durationSeconds: null });
  assert.deepEqual([nothing.category, nothing.date, nothing.year, nothing.length, nothing.type], ["FLAUTE", "–", "", "OHNE TON", "C–0"]);
  assert.equal(cassetteInfo(undefined).no, "000");
});

test("Wickel: voll am Anfang, leer am Ende, Fläche wächst gleichmäßig", () => {
  assert.equal(packRadius(0), GEO.hub);
  assert.equal(packRadius(1), GEO.max);
  assert.equal(packRadius(7), GEO.max);
  assert.equal(packRadius(NaN), GEO.hub);
  const half = packRadius(0.5);
  assert.ok(Math.abs(half ** 2 - (GEO.hub ** 2 + GEO.max ** 2) / 2) < 1e-9);
  assert.equal(tapePath("L", 0).r, GEO.max);
  assert.equal(tapePath("R", 0).r, GEO.hub);
  assert.equal(tapePath("L", 1).r, GEO.hub);
  assert.equal(tapePath("R", 1).r, GEO.max);
});

test("Bandlauf liegt als Tangente an Rolle und Wickel", () => {
  for (const side of ["L", "R"]) {
    for (const p of [0, 0.3, 1]) {
      const path = tapePath(side, p), [cx, cy] = GEO[side], [ax, ay] = side === "L" ? GEO.rollL : GEO.rollR;
      assert.ok(Math.abs(Math.hypot(path.x1 - ax, path.y1 - ay) - GEO.roll) < 1e-6);
      assert.ok(Math.abs(Math.hypot(path.x2 - cx, path.y2 - cy) - path.r) < 1e-6);
      // Tangente: Band steht senkrecht auf beiden Radien.
      const tx = path.x2 - path.x1, ty = path.y2 - path.y1;
      assert.ok(Math.abs(tx * (path.x1 - ax) + ty * (path.y1 - ay)) < 1e-6);
      assert.ok(Math.abs(tx * (path.x2 - cx) + ty * (path.y2 - cy)) < 1e-6);
    }
  }
  // Das Band läuft außen: links der linken Spule, rechts der rechten.
  assert.ok(tapePath("L", 0).x2 < GEO.L[0]);
  assert.ok(tapePath("R", 1).x2 > GEO.R[0]);
});

test("Kassette zeichnet Beschriftung, Bandstand und Spulen", () => {
  const cassette = buildCassette({ no: "009", category: "FOLGE", date: "08.12.2026", year: "2026", length: "06:12 MIN · NORMAL", type: "C–7" });
  assert.equal(cassette.attributes.viewBox, "0 0 640 400");
  for (const expected of ["BAND NR.", "009", "FOLGE", "08.12.2026", "06:12 MIN · NORMAL", "MITSCHNITT", "C–7"]) {
    assert.ok(cassette.textContent.includes(expected), expected);
  }
  const packs = () => cassette.querySelectorAll("circle").filter((c) => c.attributes.class === "k-p k-pack").map((c) => Number(c.attributes.r));
  assert.deepEqual(packs(), [GEO.max, GEO.hub]);
  setTape(cassette, 1);
  assert.deepEqual(packs(), [GEO.hub, GEO.max]);
  setSpin(cassette, 90, -45.5);
  const spins = cassette.querySelectorAll("g").filter((g) => g.attributes.class === "k-spin").map((g) => g.attributes.transform);
  assert.deepEqual(spins, ["rotate(90.00 194 176)", "rotate(-45.50 446 176)"]);
  // Fremde Knoten bleiben unberührt.
  setTape({}, 0.5);
  setSpin({}, 1, 2);
});

test("Strichcode ist je Zahl gleich und bleibt schmal", () => {
  const bars = barcodeBars(2026, 46);
  assert.equal(bars.length, 46);
  assert.deepEqual(bars, barcodeBars(2026, 46));
  assert.notDeepEqual(bars, barcodeBars(2027, 46));
  assert.ok(bars.every(([width, gap]) => width >= 1 && width <= 3 && gap >= 1 && gap <= 3));
});
