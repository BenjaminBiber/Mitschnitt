// Erzeugt die ICO-Dateien, app.png (Toast), app.icns (macOS), die Menüleisten-Vorlagen (PNG) unter src/Mitschnitt.App/Assets/
// und das Profilbild des Telegram-Bots (src/Mitschnitt.Core/Telegram/bot-photo.jpg, JPEG über jpeg.mjs)
// aus den SVG-Vorlagen daneben. fill="none" stanzt ein Loch (für die Vorlagen der Menüleiste).
// Aufruf: node tools/icons/build-icons.mjs
// Ohne npm-Abhängigkeiten und ohne Browser: Die Vorlagen bestehen nur aus <rect>, <circle> und <g> mit Füllfarbe;
// das Skript rastert sie je Größe selbst (8×8 Abtastpunkte je Pixel, ab 512 px 2×2) und packt Größen unter 256 px als 32-Bit-DIB,
// 256 px als PNG. Andere SVG-Elemente lehnt es ab, statt sie still wegzulassen.
import { readFileSync, writeFileSync } from "node:fs";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import { deflateSync } from "node:zlib";
import { encodeJpeg } from "./jpeg.mjs";

const root = resolve(dirname(fileURLToPath(import.meta.url)), "..", "..");
const assets = join(root, "src", "Mitschnitt.App", "Assets");
const SAMPLES = 8;

// Bis 40 px die vereinfachte Spule, darüber die mit Speichen.
const APP = [
  ...[16, 20, 24, 32, 40].map((size) => ({ size, svg: "logo-small.svg" })),
  ...[48, 64, 96, 128, 256].map((size) => ({ size, svg: "logo.svg" })),
];
const TRAY_SIZES = [16, 20, 24, 32, 40, 48];
const ICONS = {
  "app.ico": APP,
  "tray-normal.ico": TRAY_SIZES.map((size) => ({ size, svg: "logo-small.svg" })),
  "tray-running.ico": TRAY_SIZES.map((size) => ({ size, svg: "tray-running.svg" })),
  "tray-error.ico": TRAY_SIZES.map((size) => ({ size, svg: "tray-error.svg" })),
  "tray-disabled.ico": TRAY_SIZES.map((size) => ({ size, svg: "tray-disabled.svg" })),
};

for (const [name, frames] of Object.entries(ICONS)) {
  const images = frames.map(({ size, svg }) => ({ size, rgba: rasterize(parseSvg(svg), size) }));
  writeFileSync(join(assets, name), packIco(images));
  console.log(`${name}: ${frames.map((frame) => frame.size).join(", ")} px`);
}

// Absender-Symbol der Windows-Toasts (Mitschnitt.Desktop): 256 px PNG.
writeFileSync(join(assets, "app.png"), encodePng(256, rasterize(parseSvg("logo.svg"), 256)));
console.log("app.png: 256 px");

// Profilbild des Telegram-Bots (TelegramProfile): 640 px JPG, eingebettet in Mitschnitt.Core.
const AVATAR_SIZE = 640;
writeFileSync(join(root, "src", "Mitschnitt.Core", "Telegram", "bot-photo.jpg"),
  encodeJpeg(AVATAR_SIZE, AVATAR_SIZE, rasterize(parseSvg("telegram-avatar.svg"), AVATAR_SIZE), 92));
console.log(`bot-photo.jpg: ${AVATAR_SIZE} px`);

// Menüleiste: 44 px = 22 pt auf Retina, schwarz auf transparent; macOS nutzt nur die Deckung.
const MENUBAR_SIZE = 44;
for (const state of ["normal", "running", "error", "disabled"]) {
  const name = `menubar-${state}.png`;
  writeFileSync(join(assets, name), encodePng(MENUBAR_SIZE, rasterize(parseSvg(`menubar-${state}.svg`), MENUBAR_SIZE)));
  console.log(`${name}: ${MENUBAR_SIZE} px`);
}

// app.icns: PNG-Einträge je Typ; bis 40 px die vereinfachte Spule.
const ICNS = [["icp4", 16], ["ic11", 32], ["icp5", 32], ["ic12", 64], ["ic07", 128], ["ic13", 256], ["ic08", 256], ["ic14", 512], ["ic09", 512], ["ic10", 1024]];
const pngs = new Map();
const icnsEntries = ICNS.map(([type, size]) => {
  if (!pngs.has(size)) {
    pngs.set(size, encodePng(size, rasterize(parseSvg(size <= 40 ? "logo-small.svg" : "app-mac.svg"), size)));
  }
  return { type, data: pngs.get(size) };
});
writeFileSync(join(assets, "app.icns"), packIcns(icnsEntries));
console.log(`app.icns: ${[...pngs.keys()].join(", ")} px`);

/** Liest eine Vorlage in { viewBox, shapes } mit Formen in Malreihenfolge. */
function parseSvg(file) {
  const text = readFileSync(join(assets, file), "utf8").replace(/<!--[\s\S]*?-->/g, "");
  const fills = [];
  const shapes = [];
  let viewBox = null;
  for (const [, closing, tag, rest, selfClosing] of text.matchAll(/<(\/?)([a-z]+)\b([^>]*?)(\/?)>/gi)) {
    if (closing) {
      fills.pop();
      continue;
    }

    const attrs = Object.fromEntries([...rest.matchAll(/([\w-]+)="([^"]*)"/g)].map(([, key, value]) => [key, value]));
    const fill = attrs.fill ?? fills.at(-1);
    if (attrs.stroke || attrs.transform || attrs.opacity) {
      throw new Error(`${file}: stroke, transform und opacity werden nicht unterstützt.`);
    }

    if (tag === "svg") {
      viewBox = attrs.viewBox.split(/\s+/).map(Number);
    } else if (tag === "rect") {
      const [x, y, w, h] = ["x", "y", "width", "height"].map((key) => Number(attrs[key] ?? 0));
      shapes.push({ color: parseColor(file, fill), hit: (px, py) => px >= x && px < x + w && py >= y && py < y + h });
    } else if (tag === "circle") {
      const [cx, cy, r] = ["cx", "cy", "r"].map((key) => Number(attrs[key]));
      shapes.push({ color: parseColor(file, fill), hit: (px, py) => (px - cx) ** 2 + (py - cy) ** 2 < r * r });
    } else if (tag !== "g") {
      throw new Error(`${file}: <${tag}> wird nicht unterstützt.`);
    }

    if (!selfClosing) {
      fills.push(fill);
    }
  }

  if (!viewBox || viewBox[2] !== viewBox[3]) {
    throw new Error(`${file}: quadratische viewBox erwartet.`);
  }
  return { viewBox, shapes };
}

function parseColor(file, value) {
  if (value === "none") {
    return null;
  }
  const match = /^#([0-9a-f]{3}|[0-9a-f]{6})$/i.exec(value ?? "");
  if (!match) {
    throw new Error(`${file}: Füllfarbe als #rgb oder #rrggbb erwartet, nicht „${value}“.`);
  }
  const hex = match[1].length === 3 ? [...match[1]].map((digit) => digit + digit).join("") : match[1];
  const n = parseInt(hex, 16);
  return [n >> 16, (n >> 8) & 0xff, n & 0xff];
}

/** Rastert die Formen in size×size RGBA-Pixel; die zuletzt gemalte Form gewinnt je Abtastpunkt. */
function rasterize({ viewBox: [vx, vy, vw], shapes }, size) {
  const rgba = Buffer.alloc(size * size * 4);
  const scale = vw / size;
  // Große Bilder brauchen weniger Abtastpunkte für dieselbe Kantenglätte.
  const samples = size >= 512 ? 2 : SAMPLES;
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      let r = 0;
      let g = 0;
      let b = 0;
      let covered = 0;
      for (let sy = 0; sy < samples; sy++) {
        for (let sx = 0; sx < samples; sx++) {
          const px = vx + (x + (sx + 0.5) / samples) * scale;
          const py = vy + (y + (sy + 0.5) / samples) * scale;
          const shape = shapes.findLast((candidate) => candidate.hit(px, py));
          if (shape?.color) {
            r += shape.color[0];
            g += shape.color[1];
            b += shape.color[2];
            covered++;
          }
        }
      }
      const at = (y * size + x) * 4;
      if (covered > 0) {
        rgba[at] = Math.round(r / covered);
        rgba[at + 1] = Math.round(g / covered);
        rgba[at + 2] = Math.round(b / covered);
        rgba[at + 3] = Math.round((covered / (samples * samples)) * 255);
      }
    }
  }
  return rgba;
}

/** Packt PNG-Einträge in eine ICNS-Datei: „icns“, Gesamtlänge, dann je Eintrag Typ, Länge, Daten. */
function packIcns(entries) {
  const parts = entries.map(({ type, data }) => {
    const head = Buffer.alloc(8);
    head.write(type, 0, "latin1");
    head.writeUInt32BE(data.length + 8, 4);
    return Buffer.concat([head, data]);
  });
  const header = Buffer.alloc(8);
  header.write("icns", 0, "latin1");
  header.writeUInt32BE(8 + parts.reduce((sum, part) => sum + part.length, 0), 4);
  return Buffer.concat([header, ...parts]);
}

/** Packt quadratische RGBA-Bilder in eine ICO-Datei. */
function packIco(images) {
  const entries = images.map(({ size, rgba }) => (size >= 256 ? encodePng(size, rgba) : encodeDib(size, rgba)));
  const header = Buffer.alloc(6 + 16 * images.length);
  header.writeUInt16LE(0, 0);
  header.writeUInt16LE(1, 2);
  header.writeUInt16LE(images.length, 4);
  let offset = header.length;
  images.forEach(({ size }, i) => {
    const at = 6 + 16 * i;
    header[at] = size >= 256 ? 0 : size;
    header[at + 1] = size >= 256 ? 0 : size;
    header.writeUInt16LE(1, at + 4);
    header.writeUInt16LE(32, at + 6);
    header.writeUInt32LE(entries[i].length, at + 8);
    header.writeUInt32LE(offset, at + 12);
    offset += entries[i].length;
  });
  return Buffer.concat([header, ...entries]);
}

/** 32-Bit-BGRA-DIB von unten nach oben, mit leerer AND-Maske (die Transparenz steckt im Alphakanal). */
function encodeDib(size, rgba) {
  const maskStride = Math.ceil(size / 32) * 4;
  const dib = Buffer.alloc(40 + size * size * 4 + maskStride * size);
  dib.writeUInt32LE(40, 0);
  dib.writeInt32LE(size, 4);
  dib.writeInt32LE(size * 2, 8);
  dib.writeUInt16LE(1, 12);
  dib.writeUInt16LE(32, 14);
  dib.writeUInt32LE(size * size * 4, 20);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const from = (y * size + x) * 4;
      const to = 40 + ((size - 1 - y) * size + x) * 4;
      dib[to] = rgba[from + 2];
      dib[to + 1] = rgba[from + 1];
      dib[to + 2] = rgba[from];
      dib[to + 3] = rgba[from + 3];
    }
  }
  return dib;
}

function encodePng(size, rgba) {
  const raw = Buffer.alloc((size * 4 + 1) * size);
  for (let y = 0; y < size; y++) {
    rgba.copy(raw, y * (size * 4 + 1) + 1, y * size * 4, (y + 1) * size * 4);
  }
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(size, 0);
  ihdr.writeUInt32BE(size, 4);
  ihdr[8] = 8;
  ihdr[9] = 6;
  return Buffer.concat([
    Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
    chunk("IHDR", ihdr),
    chunk("IDAT", deflateSync(raw, { level: 9 })),
    chunk("IEND", Buffer.alloc(0)),
  ]);
}

function chunk(type, body) {
  const head = Buffer.alloc(8);
  head.writeUInt32BE(body.length, 0);
  head.write(type, 4, "latin1");
  const crc = Buffer.alloc(4);
  crc.writeUInt32BE(crc32(Buffer.concat([head.subarray(4), body])), 0);
  return Buffer.concat([head, body, crc]);
}

function crc32(buffer) {
  let crc = ~0;
  for (const byte of buffer) {
    crc ^= byte;
    for (let k = 0; k < 8; k++) {
      crc = (crc >>> 1) ^ (0xedb88320 & -(crc & 1));
    }
  }
  return ~crc >>> 0;
}
