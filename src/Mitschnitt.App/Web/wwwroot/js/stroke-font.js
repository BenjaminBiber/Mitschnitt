// Strichschrift und Linienzüge für die 3D-Zeichnung: Buchstaben aus Strecken auf einem Raster 4 × 6, wie mit dem Plotter gezogen.

/** Je Zeichen Linienzüge; ein Zug ist eine Folge von Ziffernpaaren "xy". */
export const GLYPHS = {
  A: "0004264440 0343", B: "00063645443303 3342413000", C: "4536160501103041", D: "00063645413000", E: "46060040 0333", F: "460600 0333",
  G: "45361605011030414323", H: "0006 4046 0343", I: "2026 1030 1636", K: "0006 460340", L: "060040", M: "0006234640", N: "00064046",
  O: "100105163645413010", P: "00063645443303", R: "00063645443303 2340", S: "453616050413334241301001", T: "0646 2026", U: "060110304146",
  V: "062046", Z: "06460040",
  0: "100105163645413010 1145", 1: "152620 1030", 2: "05163645440040", 3: "05163645443313 334241301001", 4: "30360242", 5: "460603334241301001",
  6: "4536160501103041423303", 7: "064610", 8: "13040516364544331302011030414233", 9: "0110304145361605041343",
  ".": "2021", ",": "2110", ":": "2122 2425", "×": "1145 1541", "–": "1333", "-": "1333", "·": "2334",
};

const ADVANCE = 5.7; // Zeichenbreite 4 plus Abstand, in Rastereinheiten

/** Breite eines Textes bei Versalhöhe cap. */
export function textWidth(str, cap) {
  const n = [...String(str)].length;
  return n > 0 ? (n * ADVANCE - (ADVANCE - 4)) * (cap / 6) : 0;
}

/**
 * Strecken [x1, y1, x2, y2] für einen Text mit Versalhöhe cap; die Grundlinie liegt bei y = 0.
 * align richtet den Text an x = 0 aus: "left", "center" oder "right". Unbekannte Zeichen bleiben leer.
 */
export function textSegs(str, cap, align = "left") {
  const u = cap / 6, out = [], width = textWidth(str, cap);
  let x = align === "center" ? -width / 2 : align === "right" ? -width : 0;
  for (const ch of String(str)) {
    for (const stroke of (GLYPHS[ch.toUpperCase()] ?? "").split(" ")) {
      for (let i = 0; i + 3 < stroke.length; i += 2) out.push([x + stroke[i] * u, stroke[i + 1] * u, x + stroke[i + 2] * u, stroke[i + 3] * u]);
    }
    x += ADVANCE * u;
  }
  return out;
}

/** Kreis um (cx, cy) in der Ebene z als n Strecken, flach als [x, y, z, x, y, z, …]. */
export function circleSegs(cx, cy, r, z, n = 32) {
  const out = [];
  for (let i = 0; i < n; i++) {
    const a = (i / n) * 2 * Math.PI, b = ((i + 1) / n) * 2 * Math.PI;
    out.push(cx + r * Math.cos(a), cy + r * Math.sin(a), z, cx + r * Math.cos(b), cy + r * Math.sin(b), z);
  }
  return out;
}

/** Rechteck in der Ebene z als vier Strecken. */
export function rectSegs(x0, y0, x1, y1, z) {
  return [x0, y0, z, x1, y0, z, x1, y0, z, x1, y1, z, x1, y1, z, x0, y1, z, x0, y1, z, x0, y0, z];
}
