// Kassette als SVG (640 × 400): Beschriftung aus der Folge, Bandwickel und Spulen nach der Abspielposition.
import { svg } from "./ui.js";

/** Maße der Zeichnung: Spulenmitten, Kern- und größter Wickelradius, Umlenkrollen. */
export const GEO = { L: [194, 176], R: [446, 176], hub: 60, max: 118, gap: 4.4, rings: 14, rollL: [72, 350], rollR: [568, 350], roll: 16 };

const clamp = (value, min, max) => Math.min(max, Math.max(min, value));

/** Sekunden als "06:12"; Stunden laufen in den Minuten weiter. */
export function formatClock(seconds) {
  const total = Number.isFinite(seconds) && seconds > 0 ? Math.floor(seconds) : 0;
  return `${String(Math.floor(total / 60)).padStart(2, "0")}:${String(total % 60).padStart(2, "0")}`;
}

/** Bandnummer einer Folge: die Kennung, dreistellig aufgefüllt ("009"). */
export function tapeNumber(id) {
  return Number.isFinite(Number(id)) && id !== null && id !== "" ? String(Math.trunc(Number(id))).padStart(3, "0") : "000";
}

/** Radius des Wickels bei Füllgrad f (0 = leer, 1 = voll); die Bandfläche wächst gleichmäßig. */
export function packRadius(f) {
  return Math.sqrt(GEO.hub ** 2 + (GEO.max ** 2 - GEO.hub ** 2) * clamp(Number.isFinite(f) ? f : 0, 0, 1));
}

/** Wickel und Bandlauf einer Seite ("L" gibt ab, "R" nimmt auf) für die Position p (0 = Anfang, 1 = Ende). */
export function tapePath(side, p) {
  const position = clamp(Number.isFinite(p) ? p : 0, 0, 1);
  const r = packRadius(side === "L" ? 1 - position : position);
  const [cx, cy] = GEO[side];
  const [ax, ay] = side === "L" ? GEO.rollL : GEO.rollR;
  // äußere Tangente von der Umlenkrolle an den Wickel
  const dx = cx - ax, dy = cy - ay;
  const angle = Math.atan2(dy, dx), spread = Math.acos((GEO.roll - r) / Math.hypot(dx, dy));
  const a = side === "L" ? angle - spread : angle + spread;
  const nx = Math.cos(a), ny = Math.sin(a);
  return { r, x1: ax + GEO.roll * nx, y1: ay + GEO.roll * ny, x2: cx + r * nx, y2: cy + r * ny };
}

/** Beschriftung der Kassette zu einer Folge { id, kind, isNothing, createdAt, durationSeconds }. */
export function cassetteInfo(episode, { timeZone } = {}) {
  const seconds = Number.isFinite(episode?.durationSeconds) && episode.durationSeconds > 0 ? episode.durationSeconds : 0;
  const created = episode?.createdAt ? new Date(episode.createdAt) : null;
  const valid = created && !Number.isNaN(created.getTime());
  return {
    no: tapeNumber(episode?.id),
    category: episode?.isNothing ? "FLAUTE" : episode?.kind === "SHORT" ? "KURZ" : "FOLGE",
    date: valid ? new Intl.DateTimeFormat("de-DE", { day: "2-digit", month: "2-digit", year: "numeric", timeZone }).format(created) : "–",
    year: valid ? new Intl.DateTimeFormat("de-DE", { year: "numeric", timeZone }).format(created) : "",
    length: seconds > 0 ? `${formatClock(seconds)} MIN · NORMAL` : "OHNE TON",
    type: `C–${Math.ceil(seconds / 60)}`,
  };
}

const parts = new WeakMap();

function reel(side) {
  const [cx, cy] = GEO[side];
  const pack = svg("circle", { class: "k-p k-pack", cx, cy, r: GEO.hub });
  const rings = Array.from({ length: GEO.rings }, () => svg("circle", { class: "k-ring", cx, cy, r: 0 }));
  const dots = Array.from({ length: 12 }, (_, i) => {
    const a = (i * Math.PI) / 6;
    return svg("circle", { class: "k-ink", cx: (cx + 47 * Math.cos(a)).toFixed(2), cy: (cy + 47 * Math.sin(a)).toFixed(2), r: 5.4 });
  });
  const teeth = Array.from({ length: 6 }, (_, i) =>
    svg("rect", { class: "k-p k-thin", x: cx - 3.5, y: cy - 27, width: 7, height: 8, transform: `rotate(${i * 60} ${cx} ${cy})` }));
  const spin = svg("g", { class: "k-spin" }, dots, svg("circle", { class: "k-s k-thin", cx, cy, r: 35 }), svg("circle", { class: "k-s", cx, cy, r: 27 }), teeth);
  const node = svg("g", { "data-reel": side }, pack, svg("g", { class: "k-rings" }, rings), svg("circle", { class: "k-p k-thin", cx, cy, r: GEO.hub }), spin);
  return { node, pack, rings, spin };
}

function screw(x, y, r = 10) {
  return [
    svg("circle", { class: "k-p k-thin", cx: x, cy: y, r }),
    svg("path", { class: "k-s k-thin", d: `M${x - r + 4} ${y}H${x + r - 4}M${x} ${y - r + 4}V${y + r - 4}` }),
  ];
}

/** Zeichnet die Kassette zur Beschriftung aus cassetteInfo(); Bandstand über setTape(), Spulen über setSpin(). */
export function buildCassette(info) {
  const text = (className, x, y, value, anchor) => svg("text", { class: className, x, y, "text-anchor": anchor }, value);
  const tapeL = svg("line", { class: "k-s k-thin", "data-tape": "L" });
  const tapeR = svg("line", { class: "k-s k-thin", "data-tape": "R" });
  const left = reel("L"), right = reel("R");
  const node = svg("svg", { class: "k", viewBox: "0 0 640 400", "aria-hidden": "true", focusable: "false" },
    svg("rect", { class: "k-p", x: 4, y: 4, width: 632, height: 392, rx: 20 }),
    svg("rect", { class: "k-p k-thin", x: 36, y: 20, width: 568, height: 284, rx: 12 }),
    svg("line", { class: "k-s k-thin", x1: 72, y1: 366, x2: 568, y2: 366 }),
    tapeL, tapeR, left.node, right.node,
    svg("path", { class: "k-p", d: "M110 396 L129 317 Q131 310 138 310 L502 310 Q509 310 511 317 L530 396" }),
    svg("circle", { class: "k-s k-thin", cx: 176, cy: 372, r: 11 }), svg("circle", { class: "k-s k-thin", cx: 464, cy: 372, r: 11 }),
    svg("rect", { class: "k-s k-thin", x: 225, y: 351, width: 22, height: 22, rx: 5 }), svg("rect", { class: "k-s k-thin", x: 393, y: 351, width: 22, height: 22, rx: 5 }),
    screw(320, 338),
    svg("circle", { class: "k-p", cx: 72, cy: 350, r: 16 }), svg("circle", { class: "k-ink", cx: 72, cy: 350, r: 8.5 }),
    svg("circle", { class: "k-p", cx: 568, cy: 350, r: 16 }), svg("circle", { class: "k-ink", cx: 568, cy: 350, r: 8.5 }),
    screw(26, 26), screw(614, 26), screw(26, 374), screw(614, 374),
    text("k-side", 50, 70, "A"),
    text("k-eyebrow", 320, 42, "BAND NR.", "middle"),
    text("k-num", 320, 80, info.no, "middle"),
    svg("rect", { class: "k-s k-thin", x: 496, y: 34, width: 96, height: 22 }),
    svg("rect", { class: "k-orange", x: 503, y: 40, width: 10, height: 10 }),
    text("k-cat", 520, 49, info.category),
    text("k-date", 320, 274, info.date, "middle"),
    text("k-len", 320, 292, info.length, "middle"),
    text("k-brand", 52, 292, "MITSCHNITT"),
    svg("g", { class: "k-pill" }, svg("rect", { x: 518, y: 272, width: 30, height: 20, rx: 10 }),
      svg("path", { class: "k-pill-play", d: "M529.5 276.5v11l9-5.5z" }),
      svg("path", { class: "k-pill-pause", d: "M528.5 277h3.4v10h-3.4zM534.3 277h3.4v10h-3.4z" })),
    text("k-type", 554, 289, info.type));
  parts.set(node, { L: { ...left, tape: tapeL }, R: { ...right, tape: tapeR } });
  setTape(node, 0);
  return node;
}

/** Bandwickel und Bandlauf für die Position p (0 = Anfang, 1 = Ende) zeichnen. */
export function setTape(cassette, p) {
  const reels = parts.get(cassette);
  if (!reels) return;
  for (const side of ["L", "R"]) {
    const path = tapePath(side, p), part = reels[side];
    part.pack.setAttribute("r", path.r.toFixed(2));
    part.rings.forEach((ring, i) => {
      const r = path.r - (i + 1) * GEO.gap;
      ring.setAttribute("r", r > GEO.hub + 1.6 ? r.toFixed(2) : "0");
    });
    part.tape.setAttribute("x1", path.x1.toFixed(2));
    part.tape.setAttribute("y1", path.y1.toFixed(2));
    part.tape.setAttribute("x2", path.x2.toFixed(2));
    part.tape.setAttribute("y2", path.y2.toFixed(2));
  }
}

/** Dreht die Spulen auf die Winkel aL und aR (Grad). */
export function setSpin(cassette, aL, aR) {
  const reels = parts.get(cassette);
  if (!reels) return;
  reels.L.spin.setAttribute("transform", `rotate(${aL.toFixed(2)} ${GEO.L[0]} ${GEO.L[1]})`);
  reels.R.spin.setAttribute("transform", `rotate(${aR.toFixed(2)} ${GEO.R[0]} ${GEO.R[1]})`);
}

/** Strichcode aus einer Zahl: Breiten und Abstände [w, gap] in Pixeln, immer dieselben für dieselbe Zahl. */
export function barcodeBars(seed, count = 46) {
  let a = seed >>> 0;
  const next = () => {
    a |= 0; a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
  return Array.from({ length: count }, () => [1 + Math.floor(next() * 3), 1 + Math.floor(next() * 3)]);
}
