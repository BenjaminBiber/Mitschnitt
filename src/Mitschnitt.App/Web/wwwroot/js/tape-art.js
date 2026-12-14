// Zugang zur 3D-Kassette: lädt das Modell (tape3d.js mit three.js) erst, wenn der Browser WebGL 2 kann, und nur einmal.
// Ohne WebGL 2 und in Tests bleibt es bei den SVG-Kassetten aus cassette.js.

let loading = null;
let material = false;

/** Liefert { snapshot, stage, showpiece, setMaterial } aus tape3d.js oder null, wenn 3D hier nicht geht. */
export function loadTape3d() {
  if (typeof window === "undefined" || !window.WebGL2RenderingContext || typeof document?.createElement !== "function") return Promise.resolve(null);
  loading ??= import("./tape3d.js").then((module) => {
    const tape3d = module.createTape3d();
    tape3d?.setMaterial(material).then(redrawAll);   // die Bilder der Werkstoffe laden nach; bis dahin steht die Zeichnung
    return tape3d;
  }).catch(() => null);
  return loading;
}

/**
 * Material-Ansicht (Einstellung materialMode): Kassette und Spieler mit Farbe und Licht statt als reine Tintenzeichnung.
 * Wirkt auf das geladene Modell sofort, sonst beim Laden; Standbilder entstehen beim nächsten Zeichnen neu.
 */
export function setMaterialMode(on) {
  if (material === (on === true)) return;
  material = on === true;
  loading?.then((tape3d) => tape3d?.setMaterial(material).then(redrawAll));
}

const watchers = new Set();
const redrawAll = () => { for (const redraw of watchers) redraw(material); };
/** Meldet, wenn die Material-Ansicht wechselt (redraw(an)): Wer Standbilder behält, holt sie dann neu. */
export function onMaterialMode(redraw) {
  watchers.add(redraw);
}

/* Übergabe zwischen Ansichten: Wer eine Folge von außerhalb des Archivs öffnet, meldet, wo ihre Kassette gerade im Fenster
   steht. Das Archiv lässt sie dann von dort ins Deck fliegen statt aus ihrer Reihe. */
const HAND_MS = 4000;
let hand = null;

/** Merkt für die Folge id das Rechteck { left, top, width, height } ihrer Kassette im Fenster. */
export function handTape(id, rect) {
  hand = rect && rect.width > 0 && rect.height > 0 ? { id, rect, at: Date.now() } : null;
}

/** true, solange für die Folge id eine Übergabe wartet. */
export function hasHandedTape(id) {
  return Boolean(hand) && hand.id === id && Date.now() - hand.at < HAND_MS;
}

/** Holt das gemerkte Rechteck für die Folge id genau einmal ab; sonst null. */
export function takeTape(id) {
  const rect = hasHandedTape(id) ? hand.rect : null;
  if (hand?.id === id || (hand && Date.now() - hand.at >= HAND_MS)) hand = null;
  return rect;
}

/**
 * Legt über die SVG-Kassette in tape (Element mit Klasse "tape") das 3D-Standbild zur Beschriftung info und zum Bandstand p.
 * Die SVG-Kassette bleibt als Platzhalter darunter. Liefert das Bild, sobald es steht.
 */
export async function dressTape(tape, info, p = 0) {
  const tape3d = await loadTape3d();
  if (!tape3d) return null;
  let img = tape.querySelector("img");
  if (!img) {
    img = document.createElement("img");
    img.className = "k3";
    img.alt = "";
    img.draggable = false;
    tape.append(img);
    tape.classList.add("has-3d");
  }
  img.src = tape3d.snapshot(info, p);
  return img;
}
