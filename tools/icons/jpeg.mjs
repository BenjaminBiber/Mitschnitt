// Baseline-JPEG ohne Abhängigkeiten (für das Profilbild des Telegram-Bots, das Telegram nur als JPG annimmt):
// YCbCr 4:4:4, Quantisierung und Huffman-Tabellen aus Anhang K der Norm, Breite und Höhe Vielfache von 8.

const ZIGZAG = [
  0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5, 12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28,
  35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51, 58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63,
];

const LUMA_Q = [
  16, 11, 10, 16, 24, 40, 51, 61, 12, 12, 14, 19, 26, 58, 60, 55, 14, 13, 16, 24, 40, 57, 69, 56, 14, 17, 22, 29, 51, 87, 80, 62,
  18, 22, 37, 56, 68, 109, 103, 77, 24, 35, 55, 64, 81, 104, 113, 92, 49, 64, 78, 87, 103, 121, 120, 101, 72, 92, 95, 98, 112, 100, 103, 99,
];
const CHROMA_Q = [
  17, 18, 24, 47, 99, 99, 99, 99, 18, 21, 26, 66, 99, 99, 99, 99, 24, 26, 56, 99, 99, 99, 99, 99, 47, 66, 99, 99, 99, 99, 99, 99,
  ...new Array(32).fill(99),
];

const DC_LUMA = { bits: [0, 1, 5, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0], values: [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11] };
const DC_CHROMA = { bits: [0, 3, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0], values: [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11] };
const AC_LUMA = {
  bits: [0, 2, 1, 3, 3, 2, 4, 3, 5, 5, 4, 4, 0, 0, 1, 0x7d],
  values: [
    0x01, 0x02, 0x03, 0x00, 0x04, 0x11, 0x05, 0x12, 0x21, 0x31, 0x41, 0x06, 0x13, 0x51, 0x61, 0x07, 0x22, 0x71, 0x14, 0x32, 0x81, 0x91, 0xa1, 0x08,
    0x23, 0x42, 0xb1, 0xc1, 0x15, 0x52, 0xd1, 0xf0, 0x24, 0x33, 0x62, 0x72, 0x82, 0x09, 0x0a, 0x16, 0x17, 0x18, 0x19, 0x1a, 0x25, 0x26, 0x27, 0x28,
    0x29, 0x2a, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3a, 0x43, 0x44, 0x45, 0x46, 0x47, 0x48, 0x49, 0x4a, 0x53, 0x54, 0x55, 0x56, 0x57, 0x58, 0x59,
    0x5a, 0x63, 0x64, 0x65, 0x66, 0x67, 0x68, 0x69, 0x6a, 0x73, 0x74, 0x75, 0x76, 0x77, 0x78, 0x79, 0x7a, 0x83, 0x84, 0x85, 0x86, 0x87, 0x88, 0x89,
    0x8a, 0x92, 0x93, 0x94, 0x95, 0x96, 0x97, 0x98, 0x99, 0x9a, 0xa2, 0xa3, 0xa4, 0xa5, 0xa6, 0xa7, 0xa8, 0xa9, 0xaa, 0xb2, 0xb3, 0xb4, 0xb5, 0xb6,
    0xb7, 0xb8, 0xb9, 0xba, 0xc2, 0xc3, 0xc4, 0xc5, 0xc6, 0xc7, 0xc8, 0xc9, 0xca, 0xd2, 0xd3, 0xd4, 0xd5, 0xd6, 0xd7, 0xd8, 0xd9, 0xda, 0xe1, 0xe2,
    0xe3, 0xe4, 0xe5, 0xe6, 0xe7, 0xe8, 0xe9, 0xea, 0xf1, 0xf2, 0xf3, 0xf4, 0xf5, 0xf6, 0xf7, 0xf8, 0xf9, 0xfa,
  ],
};
const AC_CHROMA = {
  bits: [0, 2, 1, 2, 4, 4, 3, 4, 7, 5, 4, 4, 0, 1, 2, 0x77],
  values: [
    0x00, 0x01, 0x02, 0x03, 0x11, 0x04, 0x05, 0x21, 0x31, 0x06, 0x12, 0x41, 0x51, 0x07, 0x61, 0x71, 0x13, 0x22, 0x32, 0x81, 0x08, 0x14, 0x42, 0x91,
    0xa1, 0xb1, 0xc1, 0x09, 0x23, 0x33, 0x52, 0xf0, 0x15, 0x62, 0x72, 0xd1, 0x0a, 0x16, 0x24, 0x34, 0xe1, 0x25, 0xf1, 0x17, 0x18, 0x19, 0x1a, 0x26,
    0x27, 0x28, 0x29, 0x2a, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3a, 0x43, 0x44, 0x45, 0x46, 0x47, 0x48, 0x49, 0x4a, 0x53, 0x54, 0x55, 0x56, 0x57, 0x58,
    0x59, 0x5a, 0x63, 0x64, 0x65, 0x66, 0x67, 0x68, 0x69, 0x6a, 0x73, 0x74, 0x75, 0x76, 0x77, 0x78, 0x79, 0x7a, 0x82, 0x83, 0x84, 0x85, 0x86, 0x87,
    0x88, 0x89, 0x8a, 0x92, 0x93, 0x94, 0x95, 0x96, 0x97, 0x98, 0x99, 0x9a, 0xa2, 0xa3, 0xa4, 0xa5, 0xa6, 0xa7, 0xa8, 0xa9, 0xaa, 0xb2, 0xb3, 0xb4,
    0xb5, 0xb6, 0xb7, 0xb8, 0xb9, 0xba, 0xc2, 0xc3, 0xc4, 0xc5, 0xc6, 0xc7, 0xc8, 0xc9, 0xca, 0xd2, 0xd3, 0xd4, 0xd5, 0xd6, 0xd7, 0xd8, 0xd9, 0xda,
    0xe2, 0xe3, 0xe4, 0xe5, 0xe6, 0xe7, 0xe8, 0xe9, 0xea, 0xf2, 0xf3, 0xf4, 0xf5, 0xf6, 0xf7, 0xf8, 0xf9, 0xfa,
  ],
};

for (const table of [DC_LUMA, DC_CHROMA, AC_LUMA, AC_CHROMA]) {
  if (table.bits.reduce((a, b) => a + b, 0) !== table.values.length) throw new Error("Huffman-Tabelle unvollständig.");
  table.codes = codesOf(table);
}

// Kosinus-Faktoren der 8-Punkt-DCT: COS[u][x] = c(u)/2 · cos((2x+1)uπ/16).
const COS = Array.from({ length: 8 }, (_, u) =>
  Array.from({ length: 8 }, (_, x) => (u === 0 ? Math.SQRT1_2 : 1) / 2 * Math.cos(((2 * x + 1) * u * Math.PI) / 16)));

/**
 * Kodiert RGBA-Pixel (Deckung wird auf weißem Grund verrechnet) als Baseline-JPEG.
 * @param {number} width Vielfaches von 8
 * @param {number} height Vielfaches von 8
 * @param {Buffer} rgba width·height·4 Bytes
 * @param {number} quality 1–100
 */
export function encodeJpeg(width, height, rgba, quality = 90) {
  if (width % 8 || height % 8) throw new Error("Breite und Höhe müssen Vielfache von 8 sein.");
  const scale = quality < 50 ? 5000 / quality : 200 - quality * 2;
  const quant = (table) => table.map((q) => Math.min(255, Math.max(1, Math.floor((q * scale + 50) / 100))));
  const qLuma = quant(LUMA_Q);
  const qChroma = quant(CHROMA_Q);

  const planes = [new Float64Array(width * height), new Float64Array(width * height), new Float64Array(width * height)];
  for (let i = 0; i < width * height; i++) {
    const a = rgba[i * 4 + 3] / 255;
    const r = rgba[i * 4] * a + 255 * (1 - a);
    const g = rgba[i * 4 + 1] * a + 255 * (1 - a);
    const b = rgba[i * 4 + 2] * a + 255 * (1 - a);
    planes[0][i] = 0.299 * r + 0.587 * g + 0.114 * b - 128;
    planes[1][i] = -0.168736 * r - 0.331264 * g + 0.5 * b;
    planes[2][i] = 0.5 * r - 0.418688 * g - 0.081312 * b;
  }

  const writer = bitWriter();
  const components = [
    { plane: planes[0], q: qLuma, dc: DC_LUMA, ac: AC_LUMA, last: 0 },
    { plane: planes[1], q: qChroma, dc: DC_CHROMA, ac: AC_CHROMA, last: 0 },
    { plane: planes[2], q: qChroma, dc: DC_CHROMA, ac: AC_CHROMA, last: 0 },
  ];
  const block = new Float64Array(64);
  for (let by = 0; by < height; by += 8) {
    for (let bx = 0; bx < width; bx += 8) {
      for (const component of components) {
        for (let y = 0; y < 8; y++) for (let x = 0; x < 8; x++) block[y * 8 + x] = component.plane[(by + y) * width + bx + x];
        const coefficients = quantize(dct(block), component.q);
        const diff = coefficients[0] - component.last;
        component.last = coefficients[0];
        writeValue(writer, component.dc.codes, 0, diff);
        let run = 0;
        for (let k = 1; k < 64; k++) {
          const value = coefficients[k];
          if (value === 0) { run++; continue; }
          while (run > 15) { writer.code(component.ac.codes[0xf0]); run -= 16; }
          writeValue(writer, component.ac.codes, run << 4, value);
          run = 0;
        }
        if (run > 0) writer.code(component.ac.codes[0x00]);
      }
    }
  }
  const scan = writer.finish();

  const parts = [
    Buffer.from([0xff, 0xd8]),
    segment(0xe0, Buffer.from([0x4a, 0x46, 0x49, 0x46, 0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00])),
    segment(0xdb, Buffer.from([0x00, ...ZIGZAG.map((i) => qLuma[i]), 0x01, ...ZIGZAG.map((i) => qChroma[i])])),
    segment(0xc0, Buffer.from([8, height >> 8, height & 0xff, width >> 8, width & 0xff, 3, 1, 0x11, 0, 2, 0x11, 1, 3, 0x11, 1])),
    segment(0xc4, Buffer.concat([[0x00, DC_LUMA], [0x10, AC_LUMA], [0x01, DC_CHROMA], [0x11, AC_CHROMA]]
      .map(([id, table]) => Buffer.from([id, ...table.bits, ...table.values])))),
    segment(0xda, Buffer.from([3, 1, 0x00, 2, 0x11, 3, 0x11, 0, 63, 0])),
    scan,
    Buffer.from([0xff, 0xd9]),
  ];
  return Buffer.concat(parts);
}

function segment(marker, body) {
  const head = Buffer.from([0xff, marker, (body.length + 2) >> 8, (body.length + 2) & 0xff]);
  return Buffer.concat([head, body]);
}

/** Zweidimensionale DCT eines 8×8-Blocks, zeilenweise dann spaltenweise. */
function dct(block) {
  const rows = new Float64Array(64);
  for (let y = 0; y < 8; y++) {
    for (let u = 0; u < 8; u++) {
      let sum = 0;
      for (let x = 0; x < 8; x++) sum += COS[u][x] * block[y * 8 + x];
      rows[y * 8 + u] = sum;
    }
  }
  const out = new Float64Array(64);
  for (let u = 0; u < 8; u++) {
    for (let v = 0; v < 8; v++) {
      let sum = 0;
      for (let y = 0; y < 8; y++) sum += COS[v][y] * rows[y * 8 + u];
      out[v * 8 + u] = sum;
    }
  }
  return out;
}

/** Teilt durch die Quantisierung und ordnet im Zickzack. */
function quantize(coefficients, q) {
  return ZIGZAG.map((i) => Math.round(coefficients[i] / q[i]));
}

/** Schreibt Kategorie (mit Lauflänge im oberen Halbbyte) und die Zusatzbits eines Werts. */
function writeValue(writer, codes, prefix, value) {
  const magnitude = Math.abs(value);
  const size = magnitude === 0 ? 0 : 32 - Math.clz32(magnitude);
  writer.code(codes[prefix | size]);
  if (size > 0) writer.bits(value < 0 ? value - 1 + (1 << size) : value, size);
}

function codesOf({ bits, values }) {
  const codes = [];
  let code = 0;
  let k = 0;
  for (let length = 1; length <= 16; length++) {
    for (let i = 0; i < bits[length - 1]; i++) codes[values[k++]] = { code: code++, length };
    code <<= 1;
  }
  return codes;
}

function bitWriter() {
  const bytes = [];
  let buffer = 0;
  let count = 0;
  const put = (byte) => { bytes.push(byte); if (byte === 0xff) bytes.push(0x00); };
  const writer = {
    bits(value, length) {
      for (let i = length - 1; i >= 0; i--) {
        buffer = (buffer << 1) | ((value >> i) & 1);
        if (++count === 8) { put(buffer); buffer = 0; count = 0; }
      }
    },
    code(entry) {
      if (!entry) throw new Error("Wert ohne Huffman-Code.");
      writer.bits(entry.code, entry.length);
    },
    finish() {
      if (count > 0) writer.bits(0xff, 8 - count);
      return Buffer.from(bytes);
    },
  };
  return writer;
}
