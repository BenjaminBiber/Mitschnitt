// Ein Band kann in mehreren Schlaufen gleichzeitig aus dem Schacht kommen.
// Nur der Austritt ist geführt. Danach bestimmen Trägheit, Biegung und Kontakt
// mit der Klappe, dem Tisch und den anderen Windungen, wo es liegen bleibt.
import { CatmullRomCurve3, Vector3 } from "./vendor/three.module.min.js";

export const GROUND = -1.2, WIDTH = 3.81, OPEN = 0.37, DOOR_Y = 10;
export const JAM_ANGLE = 0.49;
export const SPILL_SECONDS = 2.6;
const STEP = 1 / 120, SEGMENT = 3.6, HALF = WIDTH / 2, PASSES = 6;
const { sin, cos, PI, exp } = Math;
const unit = (v) => Math.min(1, Math.max(0, v));
const v = () => new Vector3();

export function doorAngle(t) {
  // Schnapper löst sich, Anschlag und gedämpfter Rücklauf.
  return JAM_ANGLE + exp(-9 * t) * (0.21 * sin(21 * t) - (JAM_ANGLE - 0.035) * cos(21 * t));
}

// Zeit, Austritt x, seitlicher Wurf, Höhe, Tiefe, Radius, Zahl der Windungen, Flugzeit bis zur Freigabe, im Spalt verklemmt.
// Die großen Schlaufen kommen fast gleichzeitig, die letzten bleiben am Rand hängen.
const THROWS = [
  [0.055,  29,  22,  67, 45, 17, 4.5, 0.255],
  [0.082, -31, -15,  49, 51, 16, 4.8, 0.235],
  [0.114,  10, -20,  41, 56, 18, 5.5, 0.31],
  [0.160, -15,  16,  38, 17, 13, 2.1, 0.225, true],
  [0.240,  35,  23,  25, 28, 10, 2.0, 0.24],
  [0.360,  21,   7,  36, 49, 16, 4.7, 0.28],
  [0.480, -22, -15,  29, 13, 11, 2.4, 0.215, true],
  [0.680,  16,  -6,  27,  9, 12, 2.6, 0.24, true],
  [0.930,   3,  20,  21, 16,  9, 2.3, 0.18, true],
];

/** Bahn einer auffliegenden Schlaufe. Die Wicklung hat noch Drall von der Spule.
 * Gleiche Abstände entlang des Bogens liefern die Ruhelängen für die Simulation. */
function loop([start, x, dx, height, depth, radius, turns, duration, caught], random) {
  const phase = random() * 2 * PI, tilt = random() * 2 - 1;
  const guide = [];
  for (let i = 0; i <= 120; i++) {
    const u = i / 120, a = PI * u, lift = sin(a);
    const phi = phase + 2 * turns * a + 0.7 * sin(3 * a + phase);
    const r = radius * Math.min(1, 4 * lift) * (1 + 0.28 * cos(5 * a + phase));
    const roll = tilt + 2.8 * u, curl = r * cos(phi);
    guide.push(new Vector3(
      x - 5 * cos(a) + dx * lift + radius * sin(2 * a) + curl * cos(roll),
      Math.max(19 * Math.min(1, lift * 4), height * lift + r * sin(phi) + 6 * sin(2 * a)),
      depth * lift - curl * sin(roll) + 7 * sin(2 * a)
    ));
  }
  const curve = new CatmullRomCurve3(guide);
  const target = curve.getSpacedPoints(Math.ceil(curve.getLength() / SEGMENT));
  const points = target.map(v), prev = target.map(v), width = target.map(v);
  const bend = target.map((p, i) => {
    if (i < 4 || i + 4 >= target.length) return v();
    return p.clone().multiplyScalar(2).sub(target[i - 4]).sub(target[i + 4]).clampLength(0, 15);
  });
  const entries = points.map((p) => ({ p, next: null }));
  return { start, duration, target, points, prev, width, phase, caught, bend, entries, active: false, free: false };
}

const delta = v(), tangent = v(), side = v();
/** Strecken einhalten. Auch übernächste Nachbarn koppeln, damit keine scharfen Knicke entstehen. */
function constrain(a, b, distance, stiffness) {
  delta.subVectors(b, a);
  const d = delta.length();
  if (d < 0.0001) return;
  delta.multiplyScalar(stiffness * (1 - distance / d));
  a.add(delta);
  b.sub(delta);
}

/** Die ursprüngliche Biegung über vier Segmente auf jeder Seite zurückholen,
 * lokal Knicke glätten und dann die Abstände der Bandstücke korrigieren. */
function relax({ points, bend, target }, y, z) {
  const n = points.length - 1;
  for (let i = 4; i <= n - 4; i++) {
    delta.addVectors(points[i - 4], points[i + 4]).addScaledVector(points[i], -2).add(bend[i]).multiplyScalar(0.013);
    points[i].add(delta);
    points[i - 4].addScaledVector(delta, -0.5);
    points[i + 4].addScaledVector(delta, -0.5);
  }
  for (let i = 1; i < n; i++) {
    delta.addVectors(points[i - 1], points[i + 1]).addScaledVector(points[i], -2).multiplyScalar(0.09);
    points[i].add(delta);
    points[i - 1].addScaledVector(delta, -0.5);
    points[i + 1].addScaledVector(delta, -0.5);
  }
  for (let i = 2; i <= n; i++) constrain(points[i - 2], points[i], SEGMENT * 1.97, 0.14);
  for (let i = 1; i <= n; i++) constrain(points[i - 1], points[i], SEGMENT, 0.49);
  points[0].set(target[0].x, y, z);
  points[n].set(target[n].x, y, z);
}

// Ortsgitter für den Kontakt zwischen den Lagen, ein Eintrag pro Bandstück.
const CELL = 5, offsets = [];
for (let x = -1; x <= 1; x++) for (let y = -1; y <= 1; y++) for (let z = -1; z <= 1; z++) offsets.push(x + 128 * y + 16384 * z);
function separate(loops, grid) {
  grid.clear();
  for (const l of loops) {
    if (!l.free) continue;
    for (let i = 1; i < l.points.length - 1; i++) {
      const p = l.points[i], key = Math.floor(p.x / CELL) + 128 * Math.floor(p.y / CELL) + 16384 * Math.floor(p.z / CELL);
      for (const offset of offsets) {
        for (let other = grid.get(key + offset); other; other = other.next) {
          const q = other.p;
          if (p.distanceToSquared(q) < 12.25) constrain(p, q, 3.5, 0.38);
        }
      }
      const entry = l.entries[i];
      entry.next = grid.get(key);
      grid.set(key, entry);
    }
  }
}

function widths(l) {
  // Die Breitenachse mitführen, statt an Wendepunkten die Flächennormale umzudrehen.
  const { width, phase } = l, points = l.free ? l.points : l.target;
  for (let i = 0; i < points.length; i++) {
    const w = width[i];
    tangent.subVectors(points[Math.min(points.length - 1, i + 1)], points[Math.max(0, i - 1)]).normalize();
    if (!l.free) {
      if (i === 0) w.set(cos(phase), 0, sin(phase));
      else w.copy(width[i - 1]).applyAxisAngle(tangent, 0.15 * cos(i * 0.14 + phase) + 0.065);
    } else if (i && i < points.length - 1) {
      side.addVectors(width[i - 1], width[i + 1]).multiplyScalar(0.5);
      w.lerp(side, 0.08);
    }
    w.addScaledVector(tangent, -w.dot(tangent)).normalize();
    if (w.lengthSq() < 0.5) w.set(1, 0, 0);
  }
}

/** Fester Zeitschritt in Sekunden, Längen in mm. Auch das Standbild wird bis zum selben Zeitpunkt simuliert. */
export function createSpill(random) {
  const loops = THROWS.map((params) => loop(params, random)), grid = new Map();
  let tick = 0;

  function step(t) {
    const angle = doorAngle(t), c = cos(angle), s = sin(angle);
    const lipY = DOOR_Y + 76.5 * c, lipZ = 76.5 * s;
    const y = DOOR_Y + 66 * c + 9 * s, z = 66 * s - 9 * c;
    const drag = exp(-STEP * (2.8 + 12 * unit(t - 1.2)));
    for (const l of loops) {
      if (t <= l.start) continue;
      const { points, target, prev } = l, age = t - l.start, n = points.length - 1;
      const u = unit(age / l.duration), rise = u * (2 - u);
      if (!l.active) widths(l);
      l.active = true;
      for (let i = 0; i <= n; i++) {
        const p = points[i], q = prev[i], a = target[i];
        if (!l.free || i === 0 || i === n) {
          q.copy(p);
          const base = target[0].x + 10 * i / n;
          p.set(base + (a.x - base) * rise, y + a.y * rise, z + a.z * u * (1.65 - 0.65 * u));
        } else {
          // Verlet-Integration. Die leichten Schlaufen flattern noch während des Falls.
          delta.subVectors(p, q).multiplyScalar(drag);
          q.copy(p);
          p.add(delta);
          p.y -= 1550 * STEP * STEP;
          if (l.caught) {
            // Schlaufen, die sich im Spalt verklemmt haben, federn an ihrem Wickel zurück.
            side.set(a.x, y + a.y * 0.74, z + a.z * 0.7);
            p.lerp(side, 0.011);
          }
          p.x += 180 * STEP * STEP * sin(age * 19 + i * 0.28 + l.phase) * exp(-age * 3);
        }
      }
      if (!l.free && u === 1) {
        l.free = true;
        for (let i = 1; i < n; i++) {
          const a = target[i];
          prev[i].copy(points[i]).addScaledVector(side.set(0.47 * (a.x - target[0].x), 0, a.z * 0.4), -STEP);
        }
      }
    }

    for (let pass = 0; pass < PASSES; pass++) {
      if (pass === PASSES / 2) separate(loops, grid);
      for (const l of loops) {
        if (!l.active) continue;
        const { points, prev } = l, n = points.length - 1;
        if (l.free) relax(l, y, z);
        else if (pass !== PASSES - 1) continue;
        for (let i = 1; i < n; i++) {
          const p = points[i];
          // Im Schacht bleibt ein kurzer Zulauf frei. Über den Rand kann das Band nur nach vorn fallen.
          const h = Math.min(1, Math.min(i, n - i) / 3, (t - l.start) * 22);
          const top = y + (lipY + HALF - y) * h;
          const front = Math.max(3, Math.min(lipZ, (p.y - DOOR_Y) * s / c) + HALF + 1.5);
          if (p.y < top && p.z < front) {
            if (top - p.y < front - p.z) p.y = top;
            else p.z = front;
          }
          if (p.y < GROUND + HALF) {
            p.y = GROUND + HALF;
            prev[i].lerp(p, 0.42);
          }
        }
      }
    }
    for (const l of loops) if (l.free) widths(l);
  }

  return {
    loops,
    advance(seconds) {
      const end = Math.round(Math.min(seconds, SPILL_SECONDS) / STEP);
      while (tick < end) step(++tick * STEP);
    },
  };
}
