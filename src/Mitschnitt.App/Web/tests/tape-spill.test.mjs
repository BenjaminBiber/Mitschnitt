import { test } from "node:test";
import assert from "node:assert/strict";
import { createSpill, doorAngle, GROUND, JAM_ANGLE, SPILL_SECONDS, WIDTH } from "../wwwroot/js/tape-spill.js";

function spill() {
  let seed = 41;
  return createSpill(() => ((seed = Math.imul(seed, 1664525) + 1013904223) >>> 0) / 2 ** 32);
}

test("Die Klappe springt vor dem Band auf, die Schlaufen fallen über den Rand und bleiben am Schacht", () => {
  const sim = spill();
  sim.advance(0.05);
  assert.ok(doorAngle(0.05) > doorAngle(0));
  assert.ok(sim.loops.every((l) => !l.active));
  assert.ok(doorAngle(0.12) > JAM_ANGLE);
  sim.advance(0.35);
  const flying = sim.loops.filter((l) => l.active);
  assert.ok(flying.length > 0 && flying.length < sim.loops.length);
  assert.ok(flying.some((l) => l.points.some((p) => p.y > 120 && p.z > 35)));

  sim.advance(SPILL_SECONDS);
  assert.ok(Math.abs(doorAngle(SPILL_SECONDS) - JAM_ANGLE) < 1e-6);
  assert.ok(sim.loops.some((l) => l.points.some((p) => p.y < 2 && p.z > 35)));
  assert.ok(sim.loops.some((l) => l.points.some((p) => p.y > 83)));
  for (const { points, width } of sim.loops) {
    for (const end of [points[0], points.at(-1)]) {
      assert.ok(end.y > 65 && end.y < 80 && end.z > 0 && end.z < 35);
    }
    points.forEach((p, i) => {
      assert.ok(Number.isFinite(p.length()));
      assert.ok(p.y >= GROUND + WIDTH / 2);
      assert.ok(Math.abs(width[i].length() - 1) < 1e-6);
    });
  }
});

test("Ausgelassene Bilder und reduzierte Bewegung ergeben denselben Bandsalat", () => {
  const live = spill(), still = spill();
  for (const t of [0.09, 0.27, 0.31, 0.52, 0.9, 1.12, 1.73, 2.3, SPILL_SECONDS]) live.advance(t);
  still.advance(SPILL_SECONDS);
  const pose = (sim) => sim.loops.map(({ points, width }) => [points, width]);
  assert.deepEqual(pose(live), pose(still));
});
