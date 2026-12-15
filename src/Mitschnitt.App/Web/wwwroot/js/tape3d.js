// Kassette und Kassettenspieler als 3D-Modell: echte Körper, von denen nur die Kanten als Tintenlinien gezeichnet werden.
// Läuft nur im Browser mit WebGL 2 und wird von der Folgen-Ansicht nachgeladen; ohne WebGL bleibt die SVG-Kassette.
// Mit der Einstellung materialMode stehen dieselben Körper stattdessen beleuchtet da: Werkstoffe, Schatten, Spiegelung,
// gerundete Kanten, Etikett als Aufdruck (Material-Ansicht).
// Eine Bühne (ein Canvas) für das eingelegte Deck, dazu Standbilder der Kassetten für die Liste und ein Schaustück
// (eigenes Canvas) für die Übersicht, das sich dem Zeiger zuneigt.
import * as THREE from "./vendor/three.module.min.js";
import { GEO, packRadius, tapePath } from "./cassette.js";
import { circleSegs, rectSegs, textSegs, textWidth } from "./stroke-font.js";
import { createSpill, doorAngle, DOOR_Y, OPEN, JAM_ANGLE, WIDTH, GROUND, SPILL_SECONDS } from "./tape-spill.js";

const PAPER = "#ffffff", INK = "#0c0c0c", ORANGE = "#e8541c", TAU = Math.PI * 2;
const S = 100 / 640;                         // Millimeter je Einheit der Kassetten-Zeichnung (640 × 400)
const X = (x) => (x - 320) * S, Y = (y) => (200 - y) * S;
const clamp = (value, min, max) => Math.min(max, Math.max(min, value));

THREE.ColorManagement.enabled = false;       // flache Farben, genau wie im CSS

/* Flächen sind reines Papier und dienen nur dazu, verdeckte Linien zu verdecken. */
/* Füllstand zwischen Zeichnung (0) und Material-Ansicht (1): Beim Einschalten füllt sich das Modell langsam wie ein Gefäß mit
   Flüssigkeit. Der Spiegel ist eine waagrechte Fläche im Raum, die von unten nach oben steigt: darunter steht das Material, darüber
   die Zeichnung. Er schwappt anfangs hin und her, kräuselt sich und beruhigt sich; neigt sich das Schaustück, bleibt er waagrecht.
   Alle Werkstoffe und Linien fragen denselben Spiegel ab (fillEdge: Millimeter über dem Spiegel).
   FILL_BOX: unterer und oberer Rand des Gefäßes im Raum, je Bild gesetzt; FILL_SLOSH: wie unruhig der Spiegel gerade ist (0–1). */
const FILL = { value: 0 }, FILL_T = { value: 0 }, FILL_BOX = { value: new THREE.Vector2(-42, 42) }, FILL_SLOSH = { value: 0 };
const FILL_GLSL = `uniform float uFill; uniform float uFillT; uniform vec2 uFillBox; uniform float uFillSlosh; varying vec3 vFillPos;
float fillEdge() {
  float level = mix( uFillBox.x - 9.0, uFillBox.y + 9.0, uFill );
  float slosh = 0.075 * vFillPos.x * sin( uFillT * 5.2 ) + 0.04 * vFillPos.z * sin( uFillT * 4.1 + 1.0 );                                   // die ganze Fläche kippt hin und her
  float ripple = 1.2 * sin( vFillPos.x * 0.19 + uFillT * 6.0 ) + 0.6 * sin( vFillPos.x * 0.43 - uFillT * 8.5 + vFillPos.z * 0.3 );          // Wellen laufen darüber
  return vFillPos.y - ( level + uFillSlosh * ( slosh + ripple ) + 0.22 * sin( vFillPos.x * 0.31 + uFillT * 2.6 ) );
}
`;
const KEEP_REAL = "if ( uFill < 1.0 && fillEdge() > 0.0 ) discard;", KEEP_PAPER = "if ( uFill > 0.0 && fillEdge() <= 0.0 ) discard;";
/** Baut die Abfrage des Füllstands in einen Werkstoff von three.js ein: keep lässt nur die eine Seite des Spiegels stehen. */
function fillCut(shader, keep) {
  shader.uniforms.uFill = FILL;
  shader.uniforms.uFillT = FILL_T;
  shader.uniforms.uFillBox = FILL_BOX;
  shader.uniforms.uFillSlosh = FILL_SLOSH;
  shader.vertexShader = "varying vec3 vFillPos;\n" + shader.vertexShader.replace("#include <project_vertex>", "#include <project_vertex>\nvFillPos = ( modelMatrix * vec4( transformed, 1.0 ) ).xyz;");
  shader.fragmentShader = FILL_GLSL + shader.fragmentShader.replace("void main() {", "void main() {\n" + keep);
}
const paperOnly = (material) => { material.onBeforeCompile = (shader) => fillCut(shader, KEEP_PAPER); return material; };
const realOnly = (material) => { material.onBeforeCompile = (shader) => fillCut(shader, KEEP_REAL); return material; };
const fillMat = (color) => paperOnly(new THREE.MeshBasicMaterial({ color, polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1 }));
const M = { paper: fillMat(PAPER), orange: fillMat(ORANGE) };
/* Material-Ansicht (Einstellung materialMode): Jeder Körper gibt es zweimal, als Papierfläche (PAPERS) und als beleuchteten
   Körper mit Farbe und Werkstoff (LITS); gezeigt wird je nach Schalter das eine oder das andere. Die Farbverwaltung von
   three.js bleibt für die flache Zeichnung aus; die beleuchteten Werkstoffe rechnen deshalb selbst linear (Farben werden beim
   Bauen umgerechnet) und wandeln ihr Ergebnis am Ende nach sRGB. So sehen Bühne und Standbild (Zwischenbild) gleich aus. */
const SRGB_OUT = "if ( uFill < 1.0 ) { float below = -fillEdge(); gl_FragColor.rgb = mix( gl_FragColor.rgb, vec3( 0.807, 0.089, 0.012 ), below < 0.8 ? 1.0 : 0.55 * exp( -( below - 0.8 ) / 4.5 ) ); }" +   // der Spiegel ist orange, darunter klingt die Farbe über ein paar Millimeter ab
  "gl_FragColor.rgb = mix(gl_FragColor.rgb * 12.92, 1.055 * pow(max(gl_FragColor.rgb, vec3(0.0)), vec3(1.0 / 2.4)) - 0.055, step(vec3(0.0031308), gl_FragColor.rgb));";
function encoded(material) {
  material.onBeforeCompile = (shader) => { fillCut(shader, KEEP_REAL); shader.fragmentShader = shader.fragmentShader.replace("#include <colorspace_fragment>", SRGB_OUT); };
  return material;
}
const linear = (hex) => new THREE.Color(hex).convertSRGBToLinear();
/* Kratzer und Fingerabdrücke liegen als zweite Schicht über dem Werkstoff: Sie machen ihn stellenweise matter und tönen ihn leicht.
   uWear = (Kratzer matter, Abdrücke matter, Kratzer tönen, Abdrücke tönen), uWearScale = Kacheln je Kachel des Werkstoffs. */
const WEAR_HEAD = "uniform sampler2D uScratch; uniform sampler2D uPrints; uniform vec4 uWear; uniform vec3 uTint; uniform vec2 uWearScale;\n";
const WEAR_BODY = `
#ifdef USE_ROUGHNESSMAP
  float wearScratch = texture2D( uScratch, vRoughnessMapUv * uWearScale.x ).r;
  float wearPrint = texture2D( uPrints, vRoughnessMapUv * uWearScale.y + 0.37 ).r;
  roughnessFactor = clamp( roughnessFactor + wearScratch * uWear.x + wearPrint * uWear.y, 0.04, 1.0 );
  diffuseColor.rgb = mix( diffuseColor.rgb, uTint, clamp( wearScratch * uWear.z + wearPrint * uWear.w, 0.0, 1.0 ) );
#endif
`;
/** Beleuchteter Werkstoff; wear = { amount: [4 Werte wie uWear], tint: Farbe, scale: [Kratzer, Abdrücke] } legt Gebrauchsspuren darüber. */
function solid(options, wear = null) {
  const m = new THREE.MeshStandardMaterial({ vertexColors: true, metalness: 0, envMapIntensity: 0.62, polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1, ...options });
  m.onBeforeCompile = (shader) => {
    fillCut(shader, KEEP_REAL);
    shader.fragmentShader = shader.fragmentShader.replace("#include <colorspace_fragment>", SRGB_OUT);
    if (!wear) return;
    shader.uniforms.uScratch = { value: TEX.scratches ?? null };
    shader.uniforms.uPrints = { value: TEX.prints ?? null };
    shader.uniforms.uWear = { value: new THREE.Vector4(...wear.amount) };
    shader.uniforms.uTint = { value: linear(wear.tint) };
    shader.uniforms.uWearScale = { value: new THREE.Vector2(...wear.scale) };
    shader.fragmentShader = WEAR_HEAD + shader.fragmentShader.replace("#include <roughnessmap_fragment>", "#include <roughnessmap_fragment>" + WEAR_BODY);
  };
  m.customProgramCacheKey = () => (wear ? "wear" : "plain");
  return m;
}
/* Werkstoffe: wie rau und wie metallisch ein Körper ist; seine Farbe bringt er selbst mit (tone). */
const MAT = {
  plastic: solid({ roughness: 0.5 }, { amount: [0.22, 0.16, 0.18, 0.06], tint: "#6b5a45", scale: [0.5, 0.5] }),      // Gehäuse des Spielers: Spuren dunkeln ab
  gloss: solid({ roughness: 0.24 }, { amount: [0.5, 0.3, 0.09, 0.03], tint: "#9a9a98", scale: [1, 1] }),             // Kassettenschale, Tasten, Spulenkern: Spuren hellen auf
  matte: solid({ roughness: 0.92 }),                     // Papier des Etiketts, Gummi, Filz
  metal: solid({ roughness: 0.3, metalness: 1 }, { amount: [0.3, 0.25, 0, 0], tint: "#808080", scale: [1, 1] }),
  tape: solid({ roughness: 0.36, metalness: 0.2 }),
};
const LEADER = solid({ vertexColors: false, color: linear(ORANGE), roughness: 0.5 });   // Vorspannband
/* ───────── Fotografierte Werkstoffe (Material-Ansicht): Bilder unter wwwroot/textures, Herkunft und Lizenz dort in LIZENZ.md ───────── */

/** Zufall mit festem Anfang: Jedes Band trägt seine Spuren an anderer Stelle, bei jedem Start an derselben. */
function rng(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}
const seedOf = (text) => { let h = 2166136261; for (const ch of String(text ?? "")) h = Math.imul(h ^ ch.codePointAt(0), 16777619); return h >>> 0; };
const WEAR_MM = 128;                        // eine Kachel der Bilder deckt 128 mm
const TEXTURES = {
  darkRough: "plastic-dark-rough", darkNormal: "plastic-dark-normal", lightRough: "plastic-light-rough", lightNormal: "plastic-light-normal",
  metalRough: "metal-rough", metalNormal: "metal-normal", paperColor: "paper-color", paperNormal: "paper-normal", scratches: "scratches", prints: "fingerprints",
};
const TEX = {}, AFTER_LOAD = [];            // AFTER_LOAD: Teile, die mit den Bildern etwas neu zeichnen (Etikett, Scheiben)
let texturesReady = null, texturesLoaded = false;
/** Lädt die Bilder einmal, beim ersten Einschalten der Material-Ansicht, und legt sie auf die Werkstoffe. Ein fehlendes Bild lässt den Werkstoff glatt. */
function loadTextures() {
  return texturesReady ??= new Promise((resolve) => {
    const loader = new THREE.TextureLoader(), keys = Object.keys(TEXTURES);
    let left = keys.length;
    const done = () => { if (--left === 0) resolve(); };
    for (const key of keys) {
      const texture = TEX[key] = loader.load(new URL("../textures/" + TEXTURES[key] + ".jpg", import.meta.url).href, done, undefined, done);
      texture.wrapS = texture.wrapT = THREE.RepeatWrapping;
      texture.anisotropy = 4;
    }
  }).then(() => {
    for (const key of ["lightRough", "lightNormal"]) TEX[key].repeat.set(2, 2);     // feineres Korn am Gehäuse
    for (const [kind, rough, normal, roughness, depth] of [["gloss", "darkRough", "darkNormal", 0.62, 0.3], ["plastic", "lightRough", "lightNormal", 1, 0.55], ["metal", "metalRough", "metalNormal", 0.9, 0.45]]) {
      const m = MAT[kind];
      m.roughnessMap = TEX[rough];
      m.roughness = roughness;               // das Bild gibt die Rauheit vor, dieser Wert stellt sie ein
      m.normalMap = TEX[normal];
      m.normalScale.set(depth, depth);
      m.needsUpdate = true;
    }
    texturesLoaded = true;
    for (const run of AFTER_LOAD) run();
  });
}
const loaded = (key) => (TEX[key]?.image?.width ? TEX[key].image : null);
/** Flächen-Koordinaten für die Bilder: je Dreieck von der Seite gesehen, auf die es am ehesten zeigt (1 Kachel = WEAR_MM). */
function wearUv(pos) {
  const uv = new Float32Array((pos.length / 3) * 2);
  for (let i = 0; i < pos.length; i += 9) {
    const ux = pos[i + 3] - pos[i], uy = pos[i + 4] - pos[i + 1], uz = pos[i + 5] - pos[i + 2], vx = pos[i + 6] - pos[i], vy = pos[i + 7] - pos[i + 1], vz = pos[i + 8] - pos[i + 2];
    const nx = Math.abs(uy * vz - uz * vy), ny = Math.abs(uz * vx - ux * vz), nz = Math.abs(ux * vy - uy * vx);
    const a = nz >= nx && nz >= ny ? [0, 1] : ny >= nx ? [0, 2] : [1, 2];
    for (let k = 0; k < 3; k++) { uv[((i / 3) + k) * 2] = pos[i + k * 3 + a[0]] / WEAR_MM + 0.5; uv[((i / 3) + k) * 2 + 1] = pos[i + k * 3 + a[1]] / WEAR_MM + 0.5; }
  }
  return uv;
}
/* Klare Scheibe: lässt alles durch und legt nur ihre Spiegelung und ihre Spuren darüber (ohne Wandlung nach sRGB, sonst läge ein Schleier auf dem Bild). */
const pane = (map, glow) => realOnly(new THREE.MeshStandardMaterial({ color: 0x000000, roughness: 0.05, metalness: 0, envMapIntensity: 1.6, emissive: 0xffffff, emissiveIntensity: glow, emissiveMap: map, transparent: true, depthWrite: false,
  blending: THREE.CustomBlending, blendSrc: THREE.SrcAlphaFactor, blendDst: THREE.OneFactor, blendSrcAlpha: THREE.ZeroFactor, blendDstAlpha: THREE.OneFactor }));   // Licht kommt dazu, deckt aber nichts zu: durch das Kernloch scheint der Hintergrund
/** Bild einer Scheibe, hell auf Schwarz: zuerst base(ctx), nach dem Laden kommen Kratzer und Fingerabdrücke aus den Fotos dazu (Ausschnitt ab x, y). */
function paneArt(width, height, x, y, base) {
  const c = document.createElement("canvas");
  c.width = width; c.height = height;
  const ctx = c.getContext("2d"), texture = new THREE.CanvasTexture(c);
  ctx.fillStyle = "#000";
  ctx.fillRect(0, 0, width, height);
  base?.(ctx);
  AFTER_LOAD.push(() => {
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.globalCompositeOperation = "lighter";
    for (const [key, alpha] of [["scratches", 0.6], ["prints", 0.16]]) {
      const image = loaded(key);
      if (!image) continue;
      ctx.globalAlpha = alpha;
      ctx.drawImage(image, x, y, width, height, 0, 0, width, height);
    }
    ctx.globalAlpha = 1;
    ctx.globalCompositeOperation = "source-over";
    texture.needsUpdate = true;
  });
  return texture;
}
const GLASS = pane(paneArt(512, 336, 60, 420, (ctx) => {
  // Breites, seitliches Licht auf der Klappe. Die Mitte über dem Etikett bleibt klar.
  const reflection = ctx.createLinearGradient(0, 0, 512, 220);
  for (const [stop, value] of [[0, 0.75], [0.22, 0.13], [0.223, 0], [0.72, 0], [0.9, 0.32], [1, 0]]) {
    reflection.addColorStop(stop, `rgba(255,255,255,${value})`);
  }
  ctx.fillStyle = reflection;
  ctx.fillRect(0, 0, 512, 336);
}), 0.13);
/** Lichtreflex auf der Scheibe der Kassette: zwei schräge helle Streifen. */
function streaks(ctx) {
  ctx.transform(1, 0, -0.55, 1, 0, 0);
  for (const [x, w, a] of [[70, 34, 0.9], [118, 10, 0.55]]) {
    const band = ctx.createLinearGradient(x, 0, x + w, 0);
    band.addColorStop(0, "rgba(255,255,255,0)"); band.addColorStop(0.5, "rgba(255,255,255," + a + ")"); band.addColorStop(1, "rgba(255,255,255,0)");
    ctx.fillStyle = band;
    ctx.fillRect(x, 0, w, 96);
  }
}
const SHINE = pane(paneArt(256, 96, 520, 90, streaks), 0.15);
/** Weicher Fleck unter dem Spieler: der Schatten, mit dem er auf dem Papier steht. */
function contactShadow(width, depth) {
  const c = document.createElement("canvas");
  c.width = c.height = 128;
  const ctx = c.getContext("2d"), fade = ctx.createRadialGradient(64, 64, 0, 64, 64, 64);
  fade.addColorStop(0, "rgba(0,0,0,.5)"); fade.addColorStop(0.55, "rgba(0,0,0,.22)"); fade.addColorStop(1, "rgba(0,0,0,0)");
  ctx.fillStyle = fade;
  ctx.fillRect(0, 0, 128, 128);
  return litOnly(new THREE.Mesh(new THREE.PlaneGeometry(width, depth).rotateX(-Math.PI / 2), realOnly(new THREE.MeshBasicMaterial({ map: new THREE.CanvasTexture(c), transparent: true, depthWrite: false }))));
}
const PAPERS = [], LITS = [], LAMPS = [], RELIT = [];   // RELIT: Teile, die beim Umschalten selbst etwas nachziehen
let lit = false;                           // Ziel: Material-Ansicht an; der Füllstand FILL läuft dorthin
const showPaper = () => FILL.value < 1, showReal = () => lit || FILL.value > 0;   // während des Übergangs steht beides da
const flatOnly = (node) => { node.visible = showPaper(); PAPERS.push(node); return node; };
const litOnly = (node) => { node.visible = showReal(); LITS.push(node); return node; };
function tinted(geometry, hex) {
  const c = linear(hex), n = geometry.attributes.position.count, a = new Float32Array(n * 3);
  for (let i = 0; i < n; i++) a.set([c.r, c.g, c.b], i * 3);
  geometry.setAttribute("color", new THREE.BufferAttribute(a, 3));
  return geometry;
}
/**
 * Normalen für einen beleuchteten Körper aus losen Dreiecken: Flächen, die an einer Ecke um weniger als degrees Grad
 * voneinander abweichen, gehen weich ineinander über (Rundungen, gerundete Kanten); schärfere Kanten bleiben Kanten.
 */
function creased(pos, degrees = 42) {
  const count = pos.length / 3, face = new Float32Array(pos.length), out = new Float32Array(pos.length), limit = Math.cos((degrees * Math.PI) / 180), at = new Map();
  for (let i = 0; i < pos.length; i += 9) { // Flächennormale, Länge = doppelte Fläche (große Flächen zählen mehr)
    const ux = pos[i + 3] - pos[i], uy = pos[i + 4] - pos[i + 1], uz = pos[i + 5] - pos[i + 2], vx = pos[i + 6] - pos[i], vy = pos[i + 7] - pos[i + 1], vz = pos[i + 8] - pos[i + 2];
    const nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
    for (let k = 0; k < 9; k += 3) { face[i + k] = nx; face[i + k + 1] = ny; face[i + k + 2] = nz; }
  }
  for (let v = 0; v < count; v++) {
    const key = Math.round(pos[v * 3] * 500) + "," + Math.round(pos[v * 3 + 1] * 500) + "," + Math.round(pos[v * 3 + 2] * 500), list = at.get(key);
    if (list) list.push(v); else at.set(key, [v]);
  }
  for (const list of at.values()) {
    for (const v of list) {
      const ax = face[v * 3], ay = face[v * 3 + 1], az = face[v * 3 + 2], al = Math.hypot(ax, ay, az);
      let x = 0, y = 0, z = 0;
      for (const u of list) {
        const bx = face[u * 3], by = face[u * 3 + 1], bz = face[u * 3 + 2], bl = Math.hypot(bx, by, bz);
        if (u === v || (al > 0 && bl > 0 && (ax * bx + ay * by + az * bz) / (al * bl) > limit)) { x += bx; y += by; z += bz; }
      }
      const l = Math.hypot(x, y, z) || 1;
      out[v * 3] = x / l; out[v * 3 + 1] = y / l; out[v * 3 + 2] = z / l;
    }
  }
  return out;
}
/** Beleuchteter Körper: wirft und empfängt Schatten. */
function litMesh(geometry, material) {
  const mesh = new THREE.Mesh(geometry, material);
  mesh.castShadow = true;
  mesh.receiveShadow = true;
  return litOnly(mesh);
}
/** Licht für die Material-Ansicht um den Punkt (x, y, z): eine Sonne von vorn links oben mit Schatten über span Millimeter, dazu wenig Streulicht. */
function lamps(x, y, z, span) {
  const sun = new THREE.DirectionalLight(0xffffff, 1.65), sky = new THREE.HemisphereLight(0xffffff, 0x8a7f70, 0.12), eye = sun.shadow.camera;
  sun.position.set(x - 355, y + 450, z + 560);
  sun.target.position.set(x, y, z);
  eye.left = -span; eye.right = span; eye.top = span; eye.bottom = -span; eye.near = 500; eye.far = 1150;
  sun.shadow.mapSize.set(2048, 2048);
  sun.shadow.bias = -0.0004;
  sun.shadow.normalBias = 0.12;
  sun.shadow.radius = 3;
  sun.castShadow = true;
  sun.visible = sky.visible = showReal();
  LAMPS.push(sun, sky);
  return [sun, sun.target, sky];
}
/** Umgebung, die sich in glänzenden Flächen spiegelt: ein grauer Raum mit ein paar hellen Feldern, je Renderer einmal berechnet. */
function surroundings(renderer) {
  const room = new THREE.Scene(), grey = (v) => new THREE.Color(v, v, v);
  room.add(new THREE.Mesh(new THREE.BoxGeometry(40, 40, 40), new THREE.MeshBasicMaterial({ color: new THREE.Color(0.3, 0.29, 0.27), side: THREE.BackSide })));
  for (const [w, h, v, x, y, z] of [[16, 16, 6, -6, 16, 8], [6, 20, 3, 18, 2, 6], [10, 3, 4, -4, 3, 19], [24, 10, 0.9, 0, -4, 19]]) { // Oberlicht, Streifen rechts, Streifen und Aufhellung hinter der Kamera
    const panel = new THREE.Mesh(new THREE.PlaneGeometry(w, h), new THREE.MeshBasicMaterial({ color: grey(v), side: THREE.DoubleSide }));
    panel.position.set(x, y, z);
    panel.lookAt(0, 0, 0);
    room.add(panel);
  }
  const maker = new THREE.PMREMGenerator(renderer), texture = maker.fromScene(room, 0.03).texture;
  maker.dispose();
  return texture;
}
const TONE = { shell: "#211f1e", label: "#efe6d2", metal: "#b4b1aa", tape: "#4a3324", hub: "#d8d2c4", dark: "#302f2e", player: "#e6e1d3", door: "#292928", spindle: "#494641", head: "#b9b6ae" };

/* Linien: je Strecke ein Rechteck, im Bildraum quer zur Strecke aufgezogen. Die Breite ist in Millimetern am Modell angegeben,
   der Strich wird also mit der Kassette größer und kleiner; ein Standbild und der fliegende Körper sehen dadurch gleich aus. */
const RES = { value: new THREE.Vector2(1, 1) }, PXR = { value: 1 };
const lineMat = (width, color, depth, cut = false) => new THREE.ShaderMaterial({
  uniforms: { uRes: RES, uPx: PXR, uZ: depth, uW: { value: width }, uColor: { value: new THREE.Color(color) }, uCut: { value: cut ? 1 : 0 }, uFill: FILL, uFillT: FILL_T, uFillBox: FILL_BOX, uFillSlosh: FILL_SLOSH }, side: THREE.DoubleSide,
  vertexShader: `attribute vec3 iA; attribute vec3 iB; uniform vec2 uRes; uniform float uW; uniform float uPx; uniform float uZ; varying vec3 vFillPos;
    void main(){
      vFillPos = (modelMatrix * vec4(mix(iA, iB, position.x), 1.0)).xyz;
      vec4 va = modelViewMatrix * vec4(iA, 1.0), vb = modelViewMatrix * vec4(iB, 1.0);
      va.z += 0.16 * uZ; vb.z += 0.16 * uZ;                          // knapp vor die eigene Fläche
      vec4 a = projectionMatrix * va, b = projectionMatrix * vb;
      vec2 d = (b.xy / b.w - a.xy / a.w) * uRes * 0.5; float len = length(d);
      vec2 dir = len > 1e-4 ? d / len : vec2(1.0, 0.0), n = vec2(-dir.y, dir.x);
      vec4 p = mix(a, b, position.x);
      float size = length(modelMatrix[2].xyz) / uZ;                  // Maßstab des Teils; uZ gleicht eine flachgedrückte Kassette aus
      float hw = max(0.5 * uW * uPx * size * projectionMatrix[1][1] * uRes.y * 0.5 / p.w, 0.3);
      p.xy += (n * position.y + dir * (position.x * 2.0 - 1.0)) * hw / (uRes * 0.5) * p.w;
      gl_Position = p; }`,
  fragmentShader: FILL_GLSL + "uniform vec3 uColor; uniform float uCut; void main(){ if ( uCut > 0.5 && uFill > 0.0 && fillEdge() <= 0.0 ) discard; gl_FragColor = vec4(uColor, 1.0); }",
});
/** Ein Satz Strichstärken. depth.value ist die Tiefe des Teils (1 = volle Dicke): Eine fliegende Kassette wird beim Abheben flachgedrückt. */
function lineSet() {
  const depth = { value: 1 }, make = (cut) => ({ heavy: lineMat(0.62, INK, depth, cut), mid: lineMat(0.4, INK, depth, cut), fine: lineMat(0.26, INK, depth, cut), orange: lineMat(0.62, ORANGE, depth, cut), accent: lineMat(0.4, ORANGE, depth, cut) });
  return { depth, ...make(false), cut: make(true) };   // cut: Linien der Zeichnung, die unter dem Füllstand dem Material weichen
}
const LM = lineSet();
const WEIGHTS = ["heavy", "mid", "fine", "orange", "accent"];

function fatLines(segments, material) {
  const geo = new THREE.InstancedBufferGeometry();
  geo.setAttribute("position", new THREE.Float32BufferAttribute([0, -1, 0, 1, -1, 0, 1, 1, 0, 0, 1, 0], 3));
  geo.setIndex([0, 1, 2, 0, 2, 3]);
  const buffer = new THREE.InstancedInterleavedBuffer(Float32Array.from(segments), 6, 1);
  geo.setAttribute("iA", new THREE.InterleavedBufferAttribute(buffer, 3, 0));
  geo.setAttribute("iB", new THREE.InterleavedBufferAttribute(buffer, 3, 3));
  geo.instanceCount = segments.length / 6;
  const mesh = new THREE.Mesh(geo, material);
  mesh.frustumCulled = false;
  return mesh;
}

/** Baukasten: sammelt Körper und Linien eines starren Teils und macht daraus eine Papierfläche, einen beleuchteten Körper und je Strichstärke ein Linienbündel. */
class Kit {
  /** drawn: Auch die Aufdrucke dieses Teils gehören nur zur Zeichnung (Strichschrift des Etiketts). */
  constructor(lm = LM, drawn = false) {
    this.lm = lm;
    this.ink = drawn ? lm.cut : lm;
    this.pos = [];
    this.parts = {};
    this.cur = [1, 1, 1];
    this.kind = "plastic";
    this.seg = Object.fromEntries(WEIGHTS.map((w) => [w, []]));    // Aufdrucke und Zeichen: bleiben in der Material-Ansicht
    this.edge = Object.fromEntries(WEIGHTS.map((w) => [w, []]));   // Kanten und Umrisse: nur in der Zeichnung
  }

  /** Farbe und Werkstoff (Schlüssel aus MAT) der folgenden Körper in der Material-Ansicht. */
  tone(hex, kind = "plastic") {
    const c = linear(hex);
    this.cur = [c.r, c.g, c.b];
    this.kind = kind;
    return this;
  }

  /**
   * Körper: seine Flächen verdecken, seine Kanten (Knick über angle Grad) werden Linien der Stärke w. real ist dieselbe
   * Form für die Material-Ansicht, wenn sie dort anders aussieht (gerundete Kanten); null lässt den Körper dort weg.
   */
  add(geometry, matrix, w = "mid", angle = 28, real = geometry) {
    const g = geometry.index ? geometry.toNonIndexed() : geometry.clone();
    if (matrix) g.applyMatrix4(matrix);
    const p = g.attributes.position.array;
    for (let i = 0; i < p.length; i++) this.pos.push(p[i]);
    const e = new THREE.EdgesGeometry(g, angle).attributes.position.array, s = this.edge[w];
    for (let i = 0; i < e.length; i++) s.push(e[i]);
    if (!real) return this;
    let r = g;
    if (real !== geometry) {
      r = real.index ? real.toNonIndexed() : real.clone();
      if (matrix) r.applyMatrix4(matrix);
    }
    const q = r.attributes.position.array, part = (this.parts[this.kind] ??= { pos: [], col: [] });
    for (let i = 0; i < q.length; i += 3) {
      part.pos.push(q[i], q[i + 1], q[i + 2]);
      part.col.push(this.cur[0], this.cur[1], this.cur[2]);
    }
    return this;
  }

  /** Körper, den es nur in der Material-Ansicht gibt (versenkte Schraube statt aufgesetzter Scheibe). */
  real(geometry, matrix) {
    const r = geometry.index ? geometry.toNonIndexed() : geometry.clone();
    if (matrix) r.applyMatrix4(matrix);
    const q = r.attributes.position.array, part = (this.parts[this.kind] ??= { pos: [], col: [] });
    for (let i = 0; i < q.length; i += 3) {
      part.pos.push(q[i], q[i + 1], q[i + 2]);
      part.col.push(this.cur[0], this.cur[1], this.cur[2]);
    }
    return this;
  }

  /** Linien, die nur zur Zeichnung gehören: In der Material-Ansicht steht dort die Form selbst. */
  outline(flat, w = "fine") {
    for (const v of flat) this.edge[w].push(v);
    return this;
  }

  segs(flat, w = "fine") {
    const s = this.seg[w];
    for (let i = 0; i < flat.length; i++) s.push(flat[i]);
    return this;
  }

  loop(points, z, w) {
    const a = [], n = points.length;
    for (let i = 0; i < n; i++) {
      const p = points[i], q = points[(i + 1) % n];
      a.push(p.x, p.y, z, q.x, q.y, z);
    }
    for (const v of a) this.edge[w].push(v);   // Umriss: zählt zu den Kanten
    return this;
  }

  text(str, x, y, cap, { align = "left", w = "mid", z = 0 } = {}) {
    const a = [];
    for (const [x1, y1, x2, y2] of textSegs(str, cap, align)) a.push(x + x1, y + y1, z, x + x2, y + y2, z);
    return this.segs(a, w);
  }

  build() {
    const g = new THREE.Group();
    g.userData.lines = {};
    if (this.pos.length) {
      const geo = new THREE.BufferGeometry();
      geo.setAttribute("position", new THREE.Float32BufferAttribute(this.pos, 3));
      g.userData.fill = flatOnly(new THREE.Mesh(geo, M.paper));
      // Beleuchteter Körper: je Werkstoff ein Abschnitt derselben Geometrie
      const kinds = Object.keys(this.parts), solidGeo = new THREE.BufferGeometry(), pos = [], col = [];
      for (const kind of kinds) {
        solidGeo.addGroup(pos.length / 3, this.parts[kind].pos.length / 3, solidGeo.groups.length);
        for (const v of this.parts[kind].pos) pos.push(v);
        for (const v of this.parts[kind].col) col.push(v);
      }
      solidGeo.setAttribute("position", new THREE.Float32BufferAttribute(pos, 3));
      solidGeo.setAttribute("color", new THREE.Float32BufferAttribute(col, 3));
      solidGeo.setAttribute("normal", new THREE.BufferAttribute(creased(pos), 3));
      solidGeo.setAttribute("uv", new THREE.BufferAttribute(wearUv(pos), 2));
      g.userData.solid = litMesh(solidGeo, kinds.map((kind) => MAT[kind]));
      g.userData.solid.userData.mats = g.userData.solid.material;
      g.add(g.userData.fill, g.userData.solid);
    }
    g.userData.edges = {};
    for (const w of WEIGHTS) {
      if (this.seg[w].length) g.add(g.userData.lines[w] = fatLines(this.seg[w], this.ink[w]));
      if (this.edge[w].length) g.add(g.userData.edges[w] = flatOnly(fatLines(this.edge[w], this.lm.cut[w])));
    }
    return g;
  }
}

function dispose(group) {
  group.traverse((node) => node.geometry?.dispose());
  group.removeFromParent();
}

const T = (x = 0, y = 0, z = 0, rz = 0) => new THREE.Matrix4().makeRotationZ(rz).setPosition(x, y, z);
const spoke = (angle, radius, z = 0) => new THREE.Matrix4().makeRotationZ(angle).multiply(new THREE.Matrix4().makeTranslation(0, radius, z));
const ext = (shape, depth, seg = 24) => new THREE.ExtrudeGeometry(shape, { depth, bevelEnabled: false, curveSegments: seg });
/** Wie ext(), aber mit gerundeter Kante b vorn und hinten; Umriss und Dicke bleiben gleich. Für die Material-Ansicht. */
const extR = (shape, depth, b = 0.3, seg = 24) => new THREE.ExtrudeGeometry(shape, { depth: depth - 2 * b, bevelEnabled: true, bevelThickness: b, bevelSize: b, bevelOffset: -b, bevelSegments: 4, curveSegments: seg }).translate(0, 0, b);
/** Quader mit rundum gerundeten Kanten, Mitte im Ursprung. Für die Material-Ansicht. */
const boxR = (w, h, d, r = 0.7) => extR(rrm(new THREE.Shape(), -w / 2, -h / 2, w / 2, h / 2, r), d, r * 0.7, 6).translate(0, 0, -d / 2);
const cyl = (r, h, seg = 32) => new THREE.CylinderGeometry(r, r, h, seg).rotateX(Math.PI / 2);   // Achse entlang z
const cylX = (r, h, seg = 20) => new THREE.CylinderGeometry(r, r, h, seg).rotateZ(Math.PI / 2);  // Achse entlang x
const box = (w, h, d) => new THREE.BoxGeometry(w, h, d);
const holed = (shape, holes) => { shape.holes.push(...holes); return shape; };
/** Abgerundetes Rechteck in Millimetern. */
function rrm(p, x0, y0, x1, y1, r) {
  p.moveTo(x0 + r, y0); p.lineTo(x1 - r, y0); p.quadraticCurveTo(x1, y0, x1, y0 + r); p.lineTo(x1, y1 - r); p.quadraticCurveTo(x1, y1, x1 - r, y1);
  p.lineTo(x0 + r, y1); p.quadraticCurveTo(x0, y1, x0, y1 - r); p.lineTo(x0, y0 + r); p.quadraticCurveTo(x0, y0, x0 + r, y0);
  return p;
}
/** Abgerundetes Rechteck in Einheiten der Kassetten-Zeichnung (y nach unten). */
const rr = (p, x, y, w, h, r) => rrm(p, X(x), Y(y + h), X(x + w), Y(y), r * S);
const circ = (cx, cy, r) => new THREE.Path().absarc(X(cx), Y(cy), r * S, 0, TAU, true);

/* ───────── Kassette ───────── */

const body = () => rr(new THREE.Shape(), 3, 3, 634, 394, 21);
/** Außenwand mit offenem Bandlauf an der Unterseite. Beide Konturen beginnen links unten. */
function shellWall(k) {
  const outer = body().getPoints(10).slice(1), inner = rr(new THREE.Path(), 11, 11, 618, 378, 14).getPoints(10).slice(1);
  const wall = new THREE.Shape([
    new THREE.Vector2(28, Y(397)), ...outer, new THREE.Vector2(-28, Y(397)),
    new THREE.Vector2(-28, Y(389)), ...inner.reverse(), new THREE.Vector2(28, Y(389)),
  ]);
  // Zwei leicht gefaste Halbschalen bilden die Trennfuge.
  k.add(ext(wall, 9.6), T(0, 0, -4.8), "fine", 28, null);
  const half = extR(wall, 4.8, 0.21, 8);
  k.real(half, T(0, 0, -4.8)).real(half, T());
  for (const x of [-19, -8, 8, 19]) k.add(box(2.4, 1.25, 9.6), T(x, Y(393), 0), "fine");
  k.outline([28, Y(397), 0, ...outer.flatMap(({ x, y }) => [x, y, 0, x, y, 0]), -28, Y(397), 0]);
}
function trap() {
  const s = new THREE.Shape();
  s.moveTo(X(110), Y(396)); s.lineTo(X(129), Y(317)); s.quadraticCurveTo(X(131), Y(310), X(138), Y(310)); s.lineTo(X(502), Y(310));
  s.quadraticCurveTo(X(509), Y(310), X(511), Y(317)); s.lineTo(X(530), Y(396)); s.lineTo(X(110), Y(396));
  return s;
}
const RINGS = 6, RING_N = 56, RING_STEP = 1.35;

/* Aufdruck des Etiketts in der Schrift der Oberfläche, an denselben Stellen wie die Strichschrift (Einheiten der Zeichnung). */
const LABEL_FONT = "700 20px Archivo";
// Drei parallele Druckbahnen. Die Bögen teilen sich in beiden Ansichten dieselben Kreismittelpunkte.
const TRACKS = ["#ffc45c", "#fa7623", "#da3c19"];
function labelTrack(i) {
  const path = new THREE.Path(), r = 43 + 9 * i, outer = 103 - r;
  path.moveTo(36, 154 + r); path.lineTo(42, 154 + r);
  path.absarc(42, 154, r, Math.PI / 2, 0, true);
  path.absarc(145, 142, outer, Math.PI, 1.5 * Math.PI);
  path.absarc(495, 142, outer, 1.5 * Math.PI, TAU);
  path.absarc(598, 154, r, Math.PI, Math.PI / 2, true);
  path.lineTo(604, 154 + r);
  return path.getPoints(12);
}

let sticker;
/** Ein gebogener Papierstreifen zwischen zwei abgerundeten Konturen. Sein Rand rollt sich
 *  links unten etwas auf. Oberseite, Schnittkante und Unterseite folgen derselben Wölbung. */
function stickerGeometry() {
  if (sticker) return sticker;
  const outer = rr(new THREE.Path(), 41, 22, 558, 281, 10).getPoints(8);
  const inner = rr(new THREE.Path(), 126, 106, 388, 140, 20).getPoints(8);
  const pos = [], uv = [], surface = [], edge = [], rows = 12;
  for (let i = 1; i < outer.length; i++) {
    const steps = Math.ceil(outer[i].distanceTo(outer[i - 1]) / 1.3);
    for (let j = 0; j < steps; j++) {
      const a = outer[i - 1].clone().lerp(outer[i], j / steps), b = inner[i - 1].clone().lerp(inner[i], j / steps);
      for (let row = 0; row <= rows; row++) {
        const t = row / rows, x = a.x + (b.x - a.x) * t, y = a.y + (b.y - a.y) * t;
        const curl = Math.max(0, 1 - (x - X(41) + y - Y(303)) / 9) ** 2;
        const wave = 0.06 * (1 - t) ** 4 * (1 + Math.cos(x * 1.37 + y * 0.91));
        const crease = Math.exp(-((x - 34 + 0.5 * (y - 27)) ** 2) / 0.85 - ((y - 28) ** 2) / 15);
        const z = 6.44 + 1.84 * curl + wave + 0.26 * crease;
        pos.push(x + 0.94 * curl, y + 0.94 * curl, z);
        uv.push(x / 100 + 0.5, y / 62.5 + 0.5);
      }
    }
  }
  const n = pos.length / 3;
  for (let i = 0; i < n; i += rows + 1) {
    const next = (i + rows + 1) % n;
    for (let row = 0; row < rows; row++) {
      const a = i + row, b = next + row;
      surface.push(a, b, b + 1, a, b + 1, a + 1);
    }
    for (const offset of [0, rows]) {
      const a = i + offset, b = next + offset;
      edge.push(a, a + n, b + n, a, b + n, b);
    }
  }
  const front = new THREE.BufferGeometry(), cut = new THREE.BufferGeometry();
  front.setIndex(surface);
  front.setAttribute("position", new THREE.Float32BufferAttribute(pos, 3));
  front.setAttribute("uv", new THREE.Float32BufferAttribute(uv, 2));
  front.computeVertexNormals();
  cut.setAttribute("position", new THREE.Float32BufferAttribute([...pos, ...pos.map((v, i) => i % 3 === 2 ? v - 0.43 : v)], 3));
  cut.setIndex([...edge, ...surface.map((i) => i + n)]);
  cut.computeVertexNormals();
  return sticker = { front, cut };
}

function paintLabel(canvas, mask, info) {
  const ctx = canvas.getContext("2d"), ink = "#1b1714";
  ctx.setTransform(canvas.width / 640, 0, 0, canvas.height / 400, 0, 0);
  ctx.fillStyle = TONE.label;
  ctx.fillRect(0, 0, 640, 400);
  const shade = ctx.createLinearGradient(36, 20, 604, 304);   // Licht von links oben: das Papier wird nach rechts unten etwas dunkler
  shade.addColorStop(0, "rgba(255,255,255,.3)"); shade.addColorStop(0.45, "rgba(255,255,255,0)"); shade.addColorStop(1, "rgba(80,52,24,.2)");
  ctx.fillStyle = shade;
  ctx.fillRect(0, 0, 640, 400);
  ctx.fillStyle = "#252321";
  ctx.fillRect(36, 77, 568, 175);
  ctx.fillStyle = ORANGE;
  ctx.fillRect(36, 20, 72, 57);
  TRACKS.forEach((color, i) => {
    ctx.beginPath();
    for (const { x, y } of labelTrack(i)) ctx.lineTo(x, y);
    ctx.strokeStyle = color;
    ctx.lineWidth = 7.6;
    ctx.stroke();
  });
  const paper = loaded("paperColor");
  if (paper) { // Papier aus dem Foto, über den Farbton gelegt
    ctx.globalCompositeOperation = "multiply";
    ctx.drawImage(paper, 0, 0, 640, 400);
    ctx.globalCompositeOperation = "source-over";
  }
  // Am Schnitt blitzt der helle Papierkern durch. Unmittelbar daneben dunkelt der Kleber nach.
  ctx.beginPath();
  ctx.roundRect(41, 22, 558, 281, 10);
  ctx.roundRect(126, 106, 388, 140, 20);
  for (const [width, color] of [[16, "#80582410"], [7, "#7644161a"], [4, "#64381833"], [2, "#fff1cead"]]) {
    ctx.strokeStyle = color;
    ctx.lineWidth = width;
    ctx.stroke();
  }
  // Auf dem Papier bleibt der dunkle Fuß der Schrift. Darüber liegt die glänzendere Farbschicht.
  const type = mask.getContext("2d");
  type.setTransform(mask.width / 640, 0, 0, mask.height / 400, 0, 0);
  type.fillStyle = "#000";
  type.fillRect(0, 0, 640, 400);
  const say = (text, x, y, cap, align = "left", weight = 700) => {
    ctx.save();
    ctx.shadowColor = "rgba(45,28,12,.54)";
    ctx.shadowBlur = cap > 15 ? 2 : 1;
    ctx.shadowOffsetX = cap > 15 ? 1.3 : 0.55;
    ctx.shadowOffsetY = cap > 15 ? 2.1 : 0.85;
    for (const layer of [ctx, type]) {
      layer.font = weight + " " + cap / 0.69 + "px Archivo, sans-serif";
      if ("letterSpacing" in layer) layer.letterSpacing = cap * 0.07 + "px";
      layer.textAlign = align;
      layer.fillStyle = layer === ctx ? "#503d30" : "#fff";
      layer.fillText(String(text ?? ""), x, y);
    }
    ctx.restore();
    return type.measureText(String(text ?? "")).width;
  };
  say("A", 72, 65, 33, "center", 900);
  const numberWidth = say(info.no, 320, 66, 34, "center", 900);
  say("BAND NR.", 307 - numberWidth / 2, 54, 9, "right");
  say(info.date, 320, 275, 12, "center", 800);
  say(info.length, 320, 293, 8, "center", 600);
  say("MITSCHNITT", 57, 285, 11.5, "left", 900);
  const typeWidth = say(info.type, 584, 288, 20, "right", 900);
  const stripeEnd = 573 - typeWidth;
  for (let i = 0; i < 5; i++) {
    ctx.fillStyle = i === 4 ? ORANGE : ink;
    ctx.beginPath();
    const x = stripeEnd - 43 + i * 8;
    ctx.moveTo(x, 288); ctx.lineTo(x + 7, 268); ctx.lineTo(x + 12, 268); ctx.lineTo(x + 5, 288);
    ctx.fill();
  }
  ctx.strokeStyle = ink;
  ctx.lineWidth = 1.8;
  ctx.strokeRect(483, 34, 102, 29);
  ctx.fillStyle = ORANGE;
  ctx.fillRect(491, 42, 13, 13);
  say(info.category, 545, 54, 10, "center", 800);

}

/* Bandwickel (Material-Ansicht): Die Stirnseite zeigt feine Ringe, weil jede Lage etwas anders liegt, und glänzt anisotrop wie ein
   echter Wickel: Das Licht zieht sich als heller Streifen quer über die Ringe. Bild und Glanzrichtung werden einmal gezeichnet,
   in Millimetern um die Spulenmitte bis zum größten Wickel (PACK_R); der Rand des Wickels wandert darüber, die Ringe bleiben stehen. */
const PACK_R = GEO.max * S + 0.6, PACK_CORE = 58 * S, PACK_N = 144;
let packFace = null;
function packMaterial() {
  if (packFace) return packFace;
  const n = 512, bands = new Float32Array(n), r = rng(1979), shade = document.createElement("canvas"), dir = document.createElement("canvas");
  let level = 1;
  for (let i = 0; i < n; i++) { // Lagen: Abschnitte gleicher Helligkeit, darin feines Rauschen, selten eine dunkle Fuge
    if (r() < 0.16) level = 0.78 + 0.22 * r();
    bands[i] = r() < 0.025 ? 0.62 : level * (0.93 + 0.07 * r());
  }
  shade.width = shade.height = dir.width = dir.height = n;
  const sc = shade.getContext("2d"), dc = dir.getContext("2d"), a = sc.createImageData(n, n), b = dc.createImageData(n, n);
  for (let py = 0; py < n; py++) {
    for (let px = 0; px < n; px++) {
      const x = px + 0.5 - n / 2, y = n / 2 - py - 0.5, d = Math.hypot(x, y), i = (py * n + px) * 4;
      a.data[i] = a.data[i + 1] = a.data[i + 2] = Math.round(255 * bands[Math.min(n - 1, Math.floor(d * 2))]);
      b.data[i] = Math.round(127.5 + (127.5 * x) / d);         // Glanzrichtung quer zu den Ringen, als Richtung im Bild
      b.data[i + 1] = Math.round(127.5 + (127.5 * y) / d);
      b.data[i + 2] = 255;
      a.data[i + 3] = b.data[i + 3] = 255;
    }
  }
  sc.putImageData(a, 0, 0);
  dc.putImageData(b, 0, 0);
  const map = new THREE.CanvasTexture(shade), aniso = new THREE.CanvasTexture(dir);
  map.anisotropy = 4;
  return packFace = encoded(new THREE.MeshPhysicalMaterial({
    color: linear("#5a3621"), map, roughness: 0.33, metalness: 0.16, anisotropy: 0.82, anisotropyMap: aniso, envMapIntensity: 0.52,
    polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1,
  }));
}
/** Bandwickel als beleuchteter Ring vom Kern bis zum Rand; setRadius(r) setzt den Rand in Millimetern. */
function makePack() {
  const h = 3.5, pos = [], nor = [], uv = [], idx = [], rim = [];   // rim: Ecken am Rand, mit ihrer Richtung
  const at = (x, y, z, nx, ny, nz, c, s) => {
    if (c !== undefined) rim.push(pos.length / 3, c, s);
    pos.push(x, y, z); nor.push(nx, ny, nz); uv.push(x / (2 * PACK_R) + 0.5, y / (2 * PACK_R) + 0.5);
  };
  for (const z of [h, -h]) { // Stirnseiten
    const base = pos.length / 3, up = Math.sign(z);
    for (let i = 0; i <= PACK_N; i++) {
      const c = Math.cos((i / PACK_N) * TAU), s = Math.sin((i / PACK_N) * TAU);
      at(PACK_CORE * c, PACK_CORE * s, z, 0, 0, up);
      at(c, s, z, 0, 0, up, c, s);
    }
    for (let i = 0, p = base; i < PACK_N; i++, p += 2) idx.push(...(up > 0 ? [p, p + 1, p + 3, p, p + 3, p + 2] : [p, p + 3, p + 1, p, p + 2, p + 3]));
  }
  const faces = idx.length, wall = pos.length / 3;
  for (let i = 0; i <= PACK_N; i++) { // Mantel: die äußerste Lage
    const c = Math.cos((i / PACK_N) * TAU), s = Math.sin((i / PACK_N) * TAU);
    at(c, s, h, c, s, 0, c, s);
    at(c, s, -h, c, s, 0, c, s);
  }
  for (let i = 0, p = wall; i < PACK_N; i++, p += 2) idx.push(p, p + 1, p + 3, p, p + 3, p + 2);
  const geo = new THREE.BufferGeometry();
  geo.setIndex(idx);
  geo.setAttribute("position", new THREE.Float32BufferAttribute(pos, 3));
  geo.setAttribute("normal", new THREE.Float32BufferAttribute(nor, 3));
  geo.setAttribute("uv", new THREE.Float32BufferAttribute(uv, 2));
  tinted(geo, TONE.tape);
  geo.addGroup(0, faces, 0);
  geo.addGroup(faces, idx.length - faces, 1);
  const mesh = litMesh(geo, [packMaterial(), MAT.tape]), P = geo.attributes.position, U = geo.attributes.uv;
  mesh.userData.setRadius = (r) => {
    // Bei leerer Spule fällt der Mantel mit der Nabe zusammen und würde beim Neigen flimmern.
    geo.setDrawRange(0, r <= GEO.hub * S ? 0 : geo.index.count);
    for (let i = 0; i < rim.length; i += 3) {
      const v = rim[i], x = rim[i + 1] * r, y = rim[i + 2] * r;
      P.setXY(v, x, y);
      U.setXY(v, x / (2 * PACK_R) + 0.5, y / (2 * PACK_R) + 0.5);
    }
    P.needsUpdate = U.needsUpdate = true;
  };
  mesh.userData.setRadius(GEO.max * S);
  geo.computeBoundingSphere();                // für den größten Wickel; bleibt so
  return mesh;
}

function makeHub(lm) {
  const k = new Kit(lm).tone(TONE.hub, "gloss"), ring = () => {
    const shape = holed(new THREE.Shape().absarc(0, 0, 60 * S, 0, TAU), [new THREE.Path().absarc(0, 0, 27 * S, 0, TAU, true)]);
    for (let i = 0; i < 12; i++) {
      const a = (i * Math.PI) / 6;
      shape.holes.push(new THREE.Path().absarc(47 * S * Math.cos(a), 47 * S * Math.sin(a), 5.4 * S, 0, TAU, true));
    }
    return shape;
  };
  // Material-Ansicht: gespritzter Kunststoff, alle Kanten leicht gerundet
  k.add(ext(ring(), 8, 32), T(0, 0, -4), "mid", 28, extR(ring(), 8, 0.32, 32));
  const collar = () => holed(new THREE.Shape().absarc(0, 0, 35 * S, 0, TAU), [new THREE.Path().absarc(0, 0, 27 * S, 0, TAU, true)]);
  k.add(ext(collar(), 0.8, 32), T(0, 0, 4), "fine", 28, extR(collar(), 0.8, 0.25, 32)).add(ext(collar(), 0.8, 32), T(0, 0, -4.8), "fine", 28, extR(collar(), 0.8, 0.25, 32));
  for (let i = 0; i < 6; i++) k.add(box(7 * S, 8 * S, 8), spoke((i * Math.PI) / 3, 23 * S), "fine", 28, boxR(7 * S, 8 * S, 8, 0.3));
  k.outline(circleSegs(0, 0, 31 * S, 4.83, 40), "accent").outline(circleSegs(0, 0, 58 * S, 4.03, 56), "accent");   // Ringe gehören zur Zeichnung
  // Umlaufender Rand und eine einzelne Marke zwischen zwei Löchern machen die Drehung ablesbar.
  k.real(new THREE.TorusGeometry(56 * S, 0.19, 6, 64), T(0, 0, 4));
  const angle = Math.PI / 12;
  k.tone(ORANGE, "matte").real(box(0.9, 2.45, 0.1), spoke(angle, 46 * S, 4.04));
  k.outline([39, 53].flatMap((r) => [-Math.sin(angle) * r * S, Math.cos(angle) * r * S, 4.1]), "orange");
  const g = k.build();
  // Beim schnellen Spulen verwischt der Lochkranz der Zeichnung zu Kreisen.
  g.userData.blur = fatLines([...circleSegs(0, 0, 41.6 * S, 4.05, 48), ...circleSegs(0, 0, 52.4 * S, 4.05, 48), ...circleSegs(0, 0, 47 * S, 4.05, 48)], lm.cut.mid);
  g.userData.blur.visible = false;
  g.add(g.userData.blur);
  return g;
}

/** Auf der festen Scheibe markiert jeder Strich ein weiteres Viertel der Bandlänge.
 *  In der Zeichnung steht die Skala unter dem Fenster, frei von den Linien der Wickel. */
function windowScale(k) {
  const y = Y(GEO.L[1]), z = 5.43;
  k.tone(TONE.label, "matte");
  for (const side of [-1, 1]) {
    for (let i = 1; i <= 4; i++) {
      const x = side * (X(GEO.R[0]) - packRadius(i / 4) * S), h = i % 2 ? 1.1 : 2.3;
      k.outline([x, Y(241), 6.37, x, Y(241) - h, 6.37]);
      k.real(new THREE.PlaneGeometry(0.25, h), T(x, y, z));
    }
  }
}

/** Kassette, Mitte im Ursprung, Vorderseite nach +z. Beschriftung über setInfo(), Bandstand über setTape(), Spulen über setSpin(). */
function makeCassette(lm = LM) {
  const group = new THREE.Group(), outline = body().getPoints(24);
  const win = () => rr(new THREE.Path(), 132, 112, 376, 128, 14);
  const ports = () => [circ(176, 372, 11), circ(464, 372, 11), rr(new THREE.Path(), 225, 351, 22, 22, 5), rr(new THREE.Path(), 393, 351, 22, 22, 5)];
  const k = new Kit(lm).tone(TONE.shell, "gloss"), zt = 6.37;
  // Schale: Vorder- und Rückplatte, Rand dazwischen, Etikett, Kopfsteg auf beiden Seiten
  const front = () => holed(body(), [win(), ...ports()]), back = () => holed(body(), [circ(194, 176, 30), circ(446, 176, 30)]);
  const SCREWS = [[26, 26], [614, 26], [26, 374], [614, 374]], ROLLS = [72, 568];
  // Material-Ansicht: Die Vorderplatte ist dicker und hat eine breite Rundung; so liegt das Fenster tiefer und die Kante fängt Licht.
  // Schrauben und Umlenkrollen sitzen dort in Senkungen der Platte statt obenauf.
  const sunk = () => holed(body(), [win(), ...ports(), ...SCREWS.map(([x, y]) => circ(x, y, 8)), ...ROLLS.map((x) => circ(x, 350, 17))]);
  k.add(ext(front(), 1.2), T(0, 0, 4.8), "mid", 28, extR(sunk(), 2.3, 1.1).translate(0, 0, -1.1));
  k.add(ext(back(), 1.2), T(0, 0, -6), "mid", 28, extR(back(), 1.2, 0.55));
  shellWall(k);
  k.loop(outline, 6, "heavy").loop(outline, -6, "heavy");
  const label = holed(rr(new THREE.Shape(), 36, 20, 568, 284, 12), [win()]);
  k.add(ext(label, 0.35), T(0, 0, 6), "mid", 28, null);
  for (const z of [6, -7.3]) k.add(ext(holed(trap(), ports()), 1.3), T(0, 0, z), "mid", 28, extR(holed(trap(), z > 0 ? [...ports(), circ(320, 338, 8)] : ports()), 1.3, 0.5));
  // Griffrippen am Kopfsteg. Der Platz um die Führungsöffnungen bleibt frei.
  for (const s of [-1, 1]) {
    for (let i = 0; i < 4; i++) {
      const y = Y(325 + i * 7), x = s * 21;
      k.outline([x - 5, y, 7.33, x + 5, y, 7.33]);
      k.real(cylX(0.29, 10, 10), T(x, y, 7.28));
    }
  }
  windowScale(k);
  k.tone(TONE.metal, "metal");
  for (const x of ROLLS) {
    k.add(cyl(16 * S, 0.5), T(X(x), Y(350), 6.25), "mid", 28, null).add(cyl(8.5 * S, 0.9), T(X(x), Y(350), 6.45), "mid", 28, null).add(cyl(16 * S, 7), T(X(x), Y(350), 0), "fine");
    k.real(cyl(15.5 * S, 1.4), T(X(x), Y(350), 4.7)).real(cyl(8.5 * S, 0.5), T(X(x), Y(350), 5.55));                 // Kappe der Rolle, unter der Oberfläche
    k.real(new THREE.TorusGeometry(8 * S, 0.12, 6, 32), T(X(x), Y(350), 5.77));
    k.tone(TONE.dark, "matte").real(cyl(0.63, 0.08), T(X(x), Y(350), 5.83));
    k.tone(ORANGE, "matte").real(new THREE.RingGeometry(11 * S, 13 * S, 32), T(X(x), Y(350), 5.42)).tone(TONE.metal, "metal");
  }
  for (const [x, y, z] of [...SCREWS.map(([sx, sy]) => [sx, sy, 6]), [320, 338, 7.3]]) {
    const r = 6 * S, cx = X(x), cy = Y(y), top = z - 0.55, tall = z > 6 ? 0.7 : 1;
    k.add(cyl(10 * S, 0.3, 20), T(cx, cy, z + 0.15), "fine", 28, null).outline([cx - r, cy, z + 0.32, cx + r, cy, z + 0.32, cx, cy - r, z + 0.32, cx, cy + r, z + 0.32]);
    k.real(cyl(1.15, tall, 20), T(cx, cy, top - tall / 2));                                                         // Schraubenkopf in der Senkung, mit Kreuzschlitz
    k.tone(TONE.dark, "matte").real(box(1.7, 0.28, 0.12), T(cx, cy, top + 0.04)).real(box(0.28, 1.7, 0.12), T(cx, cy, top + 0.04)).tone(TONE.metal, "metal");
  }
  k.tone(TONE.label, "matte").add(box(105 * S, 29 * S, 0.15), T(X(535.5), Y(48.5), 6.425), "fine", 28, null).tone(TONE.tape, "tape");
  k.outline([X(36), Y(77), zt, X(604), Y(77), zt, X(108), Y(20), zt, X(108), Y(77), zt]);
  TRACKS.forEach((_, i) => {
    const points = labelTrack(i);
    for (let j = 1; j < points.length; j++) {
      const a = points[j - 1], b = points[j];
      k.outline([X(a.x), Y(a.y), zt, X(b.x), Y(b.y), zt], i === 1 ? "orange" : "accent");
    }
  });
  for (const x of ROLLS) k.outline(circleSegs(X(x), Y(350), 12 * S, 6.52, 28), "accent");
  for (const x of [-42, 42]) { // Löschschutz auf der Oberkante
    const y = Y(3) + 0.02;
    k.segs([x - 3.5, y, -2.5, x + 3.5, y, -2.5, x + 3.5, y, -2.5, x + 3.5, y, 2.5, x + 3.5, y, 2.5, x - 3.5, y, 2.5, x - 3.5, y, 2.5, x - 3.5, y, -2.5]);
  }
  k.add(box((568 - 72) * S, 0.14, 3.8), T(0, Y(366), 0), "fine").tone("#7a5a3c", "matte").add(box(34 * S, 8 * S, 3), T(0, Y(380), 0), "fine");   // Bandlauf unten, Andruckfilz
  const tag = flatOnly(new THREE.Mesh(new THREE.PlaneGeometry(13 * S, 13 * S), M.orange));
  tag.position.set(X(497.5), Y(48.5), 6.53);
  const pane = litOnly(new THREE.Mesh(new THREE.ShapeGeometry(rr(new THREE.Shape(), 132, 112, 376, 128, 14), 12), SHINE));   // Scheibe im Fenster, mit Lichtreflex
  for (let i = 0, at = pane.geometry.attributes.position, uv = pane.geometry.attributes.uv; i < at.count; i++) uv.setXY(i, (at.getX(i) / S + 320 - 132) / 376, (at.getY(i) / S + 200 - 160) / 128);
  pane.position.z = 5.4;
  // Etikett und Schrift teilen dieselbe gekrümmte Oberfläche.
  const art = document.createElement("canvas"), mask = document.createElement("canvas");
  art.width = mask.width = 1280; art.height = mask.height = 800;
  const print = new THREE.CanvasTexture(art), letters = new THREE.CanvasTexture(mask);
  const { front: paper, cut } = stickerGeometry();
  print.colorSpace = THREE.SRGBColorSpace;
  print.anisotropy = letters.anisotropy = 4;
  const edge = litMesh(cut, solid({ vertexColors: false, color: linear("#c8af85"), roughness: 1, side: THREE.DoubleSide }));
  const face = litMesh(paper, encoded(new THREE.MeshStandardMaterial({ map: print, roughness: 0.92, envMapIntensity: 0.62 })));
  const ink = litMesh(paper, encoded(new THREE.MeshStandardMaterial({
    color: linear("#151312"), alphaMap: letters, transparent: true, alphaTest: 0.06, bumpMap: letters, bumpScale: 0.95, roughness: 0.4, envMapIntensity: 0.4,
  })));
  ink.castShadow = false;  // Der kurze Schatten der Druckfarbe liegt bereits im Papierbild.
  ink.position.z = 0.14;
  // Erst die Schrift, dann die beiden transparenten Scheiben davor.
  ink.renderOrder = -1;
  const shell = k.build(), wearAt = shell.userData.solid.geometry.attributes.uv, wearBase = wearAt.array.slice();
  const stickerGroup = new THREE.Group();
  stickerGroup.add(edge, face, ink);
  group.add(shell, tag, pane, stickerGroup);

  const reels = {};
  for (const side of ["L", "R"]) {
    const [cx, cy] = GEO[side], reel = new THREE.Group();
    reel.position.set(X(cx), Y(cy), 0);
    const pack = new THREE.Group();
    pack.add(flatOnly(new THREE.Mesh(cyl(1, 7, 72), M.paper)), flatOnly(fatLines([...circleSegs(0, 0, 1, 3.5, 72), ...circleSegs(0, 0, 1, -3.5, 72)], lm.cut.mid)));
    const ringSegs = [];
    for (let i = 0; i < RINGS; i++) ringSegs.push(...circleSegs(0, 0, GEO.hub * S + (i + 1) * RING_STEP, 3.52, RING_N));
    const rings = fatLines(ringSegs, lm.cut.fine), hub = makeHub(lm), wound = makePack();   // Windungen der Zeichnung; in der Material-Ansicht der Wickel
    reel.add(pack, wound, rings, hub);
    const tape = new Kit(lm).tone(TONE.tape, "tape").add(box(1, 0.14, 3.8), null, "fine").build();
    group.add(reel, tape);
    reels[side] = { pack, wound, rings, hub, tape };
  }

  let texts = null, shown = null;
  const relit = () => { if (texts) texts.visible = showPaper(); };   // die Strichschrift weicht in der Material-Ansicht dem Aufdruck
  RELIT.push(relit);
  const reprint = () => {
    if (!shown || !texturesLoaded) return;
    paintLabel(art, mask, shown);
    print.needsUpdate = letters.needsUpdate = true;
  };
  const dressLabel = () => { // Papier: Relief aus dem Foto, Aufdruck mit Papierbild neu
    face.material.normalMap = TEX.paperNormal;
    face.material.normalScale.set(0.4, 0.4);
    face.material.needsUpdate = true;
    reprint();
  };
  AFTER_LOAD.push(dressLabel);
  if (texturesLoaded) dressLabel();
  if (typeof document !== "undefined") document.fonts?.load?.(LABEL_FONT).then(reprint, () => {});
  return {
    group,
    /** Beschriftung aus cassetteInfo(): { no, category, date, length, type }. */
    setInfo(info) {
      if (texts) dispose(texts);
      texts = new Kit(lm, true)
        .text("A", X(72), Y(65), 33 * S, { align: "center", w: "heavy", z: zt })
        .text("BAND NR.", X(309) - textWidth(info.no, 34 * S) / 2, Y(54), 9 * S, { align: "right", w: "fine", z: zt })
        .text(info.no, X(320), Y(66), 34 * S, { align: "center", w: "heavy", z: zt })
        .text(info.category, X(546), Y(54), 10 * S, { align: "center", w: "fine", z: 6.52 })
        .text(info.date, X(320), Y(275), 12 * S, { align: "center", z: zt })
        .text(info.length, X(320), Y(293), 8 * S, { align: "center", w: "fine", z: zt })
        .text("MITSCHNITT", X(51), Y(285), 11.5 * S, { z: zt })
        .text(info.type, X(590), Y(288), 20 * S, { align: "right", w: "heavy", z: zt })
        .build();
      group.add(texts);
      relit();
      shown = info;
      const r = rng(seedOf(info.no)), ox = r(), oy = r();   // jedes Band trägt seine Spuren an anderer Stelle
      stickerGroup.rotation.z = (r() - 0.5) * 0.012;         // von Hand geklebt, höchstens ein Drittelgrad schief
      for (let i = 0; i < wearBase.length; i += 2) { wearAt.array[i] = wearBase[i] + ox; wearAt.array[i + 1] = wearBase[i + 1] + oy; }
      wearAt.needsUpdate = true;
      reprint();
    },
    setTape(p) {
      const position = clamp(Number.isFinite(p) ? p : 0, 0, 1), leader = position < 0.012 || position > 0.988;
      for (const side of ["L", "R"]) {
        const path = tapePath(side, position), { pack, wound, rings, tape } = reels[side], r = path.r * S;
        pack.scale.set(r, r, 1);
        wound.userData.setRadius(r);
        let shown = 0;
        for (let i = 0; i < RINGS; i++) if (GEO.hub * S + (i + 1) * RING_STEP < r - 0.7) shown++;
        rings.geometry.instanceCount = shown * RING_N;
        const x1 = X(path.x1), y1 = Y(path.y1), x2 = X(path.x2), y2 = Y(path.y2);
        tape.position.set((x1 + x2) / 2, (y1 + y2) / 2, 0);
        tape.rotation.z = Math.atan2(y2 - y1, x2 - x1);
        tape.scale.x = Math.hypot(x2 - x1, y2 - y1);
        tape.userData.fill.material = leader ? M.orange : M.paper;       // Vorspannband
        tape.userData.solid.material = leader ? LEADER : tape.userData.solid.userData.mats;
        tape.userData.edges.fine.material = leader ? lm.cut.orange : lm.cut.fine;
      }
    },
    setSpin(aL, aR) {
      reels.L.hub.rotation.z = (-aL * Math.PI) / 180;
      reels.R.hub.rotation.z = (-aR * Math.PI) / 180;
    },
/** Drückt die Kassette flach (f = 1: volle Dicke). Ganz flach sieht sie aus wie ihr Standbild, auch weit am Bildrand. */
    setDepth(f) {
      lm.depth.value = f;
      group.scale.z = group.scale.x * f;
    },
    /** Schnelles Spulen: Der Lochkranz verwischt zu Kreisen; die Windungen des Bands bleiben stehen. */
    setFast(left, right = left) {
      reels.L.hub.userData.blur.visible = left;
      reels.R.hub.userData.blur.visible = right;
    },
  };
}

/* ───────── Spieler: klein und schlicht, kaum größer als die Kassette ───────── */

const PW = 130, PH = 96, PD = 30, CAV = 17;      // Gehäuse, Schachttiefe
const REST_Y = 35.25, REST_Z = -9, RISE = 72, HEAD0 = DOOR_Y - 3.5, HEAD_UP = 4, CY = DOOR_Y + REST_Y;
const ICONS = {
  rew: [[[11, 6], [11, 18], [2.5, 12]], [[21, 6], [21, 18], [12.5, 12]]],
  play: [[[7, 4.5], [7, 19.5], [19, 12]]],
  pause: [[[6, 5], [10, 5], [10, 19], [6, 19]], [[14, 5], [18, 5], [18, 19], [14, 19]]],
  ff: [[[3, 6], [3, 18], [11.5, 12]], [[13, 6], [13, 18], [21.5, 12]]],
  eject: [[[12, 4.5], [20, 14], [4, 14]], [[4, 16.5], [20, 16.5], [20, 19.5], [4, 19.5]]],
};
const KEY_NAMES = ["rew", "play", "ff", "rate", "eject"];        // wie die Tasten des Decks in player.js
const HIT = new THREE.MeshBasicMaterial({ colorWrite: false, depthWrite: false });
function iconSegs(polys, cx, cy) {
  const a = [], z = 0.03;
  for (const pts of polys) {
    for (let i = 0; i < pts.length; i++) {
      const [x1, y1] = pts[i], [x2, y2] = pts[(i + 1) % pts.length];
      a.push(cx + (x1 - 12) * 0.2, cy + (12 - y1) * 0.2, z, cx + (x2 - 12) * 0.2, cy + (12 - y2) * 0.2, z);
    }
  }
  return a;
}

/** Schlitzschraube mit dunkler Fuge und gewölbtem Metallrand auf der Front. */
function panelScrew(k, x, y, angle) {
  const c = Math.cos(angle) * 0.8, s = Math.sin(angle) * 0.8;
  k.outline(circleSegs(x, y, 1.1, 0.03, 20)).outline([x - c, y - s, 0.03, x + c, y + s, 0.03]);
  k.tone(INK, "matte").real(cyl(1.25, 0.09), T(x, y, 0.04));
  k.tone(TONE.metal, "metal").real(cyl(1, 0.2), T(x, y, 0.14))
    .real(new THREE.TorusGeometry(0.93, 0.13, 6, 24), T(x, y, 0.14));
  k.tone(TONE.dark, "matte").real(box(1.8, 0.32, 0.05), T(x, y, 0.25, angle));
}

/** Einzeln aufgesetzte Buchstaben mit gefasten Kanten. Die Zeichnung behält die Strichschrift. */
function nameplate(k, z) {
  const letters = {
    M: "0,0 0,10 3,10 5,5 7,10 10,10 10,0 7.5,0 7.5,5.6 5.7,1.3 4.3,1.3 2.5,5.6 2.5,0",
    I: "0,0 0,10 2.6,10 2.6,0",
    T: "0,10 8,10 8,7.7 5.3,7.7 5.3,0 2.7,0 2.7,7.7 0,7.7",
    S: "0,0 0,2.2 5.5,2.2 5.5,3.8 1.4,3.8 0,5.2 0,8.6 1.4,10 8,10 8,7.8 2.5,7.8 2.5,6.2 6.6,6.2 8,4.8 8,1.4 6.6,0",
    C: "0,1.6 0,8.4 1.6,10 8,10 8,7.7 2.6,7.7 2.6,2.3 8,2.3 8,0 1.6,0",
    H: "0,0 0,10 2.6,10 2.6,6.3 5.8,6.3 5.8,10 8.4,10 8.4,0 5.8,0 5.8,4 2.6,4 2.6,0",
    N: "0,0 0,10 2.5,10 6,4.4 6,10 8.5,10 8.5,0 6,0 2.5,5.6 2.5,0",
  };
  k.tone("#201f1e", "gloss");
  let x = -43;
  for (const char of "MITSCHNITT") {
    const points = letters[char].split(" ").map((pair) => {
      const [u, v] = pair.split(",").map(Number);
      return new THREE.Vector2(u * 0.47, v * 0.46);
    });
    k.real(extR(new THREE.Shape(points), 0.68, 0.12), T(x, 68.3, z));
    x += Math.max(...points.map((p) => p.x)) + 0.87;
  }
  for (const [x1, y1, x2, y2] of textSegs("MITSCHNITT", 4.2)) {
    k.outline([x1 - 43, y1 + 68.5, z, x2 - 43, y2 + 68.5, z], "heavy");
  }
}

/** Drei Ziffernrollen, 000 bis 999. Nur ihre Bildausschnitte bewegen sich, auch beim Spulen. */
function counter(door) {
  const art = document.createElement("canvas");
  art.width = 96; art.height = 1280;
  const ctx = art.getContext("2d");
  ctx.fillStyle = "#121211";
  ctx.fillRect(0, 0, art.width, art.height);
  ctx.font = "bold 104px monospace";
  ctx.textAlign = "center";
  for (let digit = 0; digit < 10; digit++) {
    const y = digit * 128, roll = ctx.createLinearGradient(0, y, 0, y + 128);
    for (const [t, shade] of [[0, "#070706"], [0.35, "#444441"], [0.7, "#272724"], [1, "#090908"]]) roll.addColorStop(t, shade);
    ctx.fillStyle = roll;
    ctx.fillRect(4, y, 88, 128);
    ctx.fillStyle = "#fff8e6";
    ctx.fillText(String(digit), 48, y + 100);
  }
  const geo = new THREE.PlaneGeometry(13.5, 5.6, 3, 1).toNonIndexed(), uv = geo.attributes.uv;
  const original = uv.clone();
  const digits = litOnly(new THREE.Mesh(geo, realOnly(new THREE.MeshBasicMaterial({ map: new THREE.CanvasTexture(art) }))));
  digits.position.set(41, 70.5, 1.03);
  door.add(digits);
  const drawn = flatOnly(new THREE.Group());
  drawn.position.copy(digits.position);
  door.add(drawn);
  const glyphs = Array.from({ length: 10 }, (_, d) => {
    const lines = textSegs(String(d), 3.9, "center").flatMap(([x1, y1, x2, y2]) => [x1, y1 - 1.95, 0, x2, y2 - 1.95, 0]);
    return fatLines(lines, LM.cut.mid);
  });
  const wheels = [-4.5, 0, 4.5].map((x) => {
    const wheel = glyphs[0].clone();
    wheel.position.x = x;
    drawn.add(wheel);
    return wheel;
  });
  let displayed = -1;
  return (position) => {
    const value = Math.round(clamp(Number.isFinite(position) ? position : 0, 0, 1) * 999);
    if (displayed === value) return;
    displayed = value;
    for (let i = 0; i < 3; i++) {
      const digit = Math.floor(value / 10 ** (2 - i)) % 10;
      wheels[i].geometry = glyphs[digit].geometry;
      for (let v = 0; v < 6; v++) {
        const j = i * 6 + v;
        uv.setXY(j, original.getX(j) * 3 - i, 1 - (digit + 0.98 - 0.96 * original.getY(j)) / 10);
      }
    }
    uv.needsUpdate = true;
  };
}

function makePlayer() {
  const group = new THREE.Group(), z = 0.03, zb = -CAV + 0.03;
  const outline = () => rrm(new THREE.Shape(), -PW / 2, 0, PW / 2, PH, 10);
  const k = new Kit().tone(TONE.player), rim = outline().getPoints(16);
  const bay = new THREE.Path();
  bay.moveTo(-59, 9); bay.lineTo(-59, 87); bay.lineTo(59, 87); bay.lineTo(59, 9); bay.lineTo(-59, 9);
  k.add(ext(holed(outline(), [bay]), CAV), T(0, 0, -CAV), "mid", 28, extR(holed(outline(), [bay]), CAV, 1.1))    // Vorder- und Rückschale
    .add(ext(outline(), PD - CAV), T(0, 0, -PD), "mid", 28, extR(outline(), PD - CAV, 1.1));
  k.loop(rim, 0, "heavy").loop(rim, -PD, "heavy");
  k.loop(rrm(new THREE.Shape(), -PW / 2 + 2.2, 2.2, PW / 2 - 2.2, PH - 2.2, 8).getPoints(16), z, "fine");  // umlaufende Fase
  k.text("STEREO", 53, 3.1, 2.8, { align: "right", w: "mid", z });
  for (const [i, color] of TRACKS.entries()) {
    const y = 5.7 - 1.2 * i;
    k.outline([-53, y, z, 25, y, z], "accent");
    k.tone(color, "matte").real(new THREE.PlaneGeometry(78, 0.94), T(-14, y, z));
  }
  for (const x of [30, 32.2]) k.segs(circleSegs(x, 4.5, 1.6, z, 24), "mid");
  panelScrew(k, -58.5, 91.3, 0.75);
  panelScrew(k, 58.5, 91.3, -0.3);
  for (const x of [-32.4, -10.8, 10.8, 32.4]) k.segs([x, 88.6, z, x, 94, z]);                                            // Trennstriche zwischen den Zeichen
  k.segs(rectSegs(-24, 9.6, 24, 13, zb));                                                                  // Rückwand des Schachts
  for (const s of [-1, 1]) k.segs(circleSegs(s * 53, 81, 1.1, zb, 12)).segs(circleSegs(s * 53, 15, 1.1, zb, 12));
  // Dunkle Auskleidung hinter der Klappe und unter den Tasten.
  k.tone("#25231f", "matte").real(box(118, 78, 0.4), T(0, 48, -CAV + 0.2));
  for (const x of [-58.5, 58.5]) k.real(box(1, 78, 15), T(x, 48, -9));
  k.real(box(116, 0.5, 15), T(0, 86.75, -9));
  for (const x of [-39.5, 39.5]) k.real(box(37, 1, 15), T(x, 9.5, -9));
  k.real(boxR(109, 0.75, 12, 0.45), T(0, PH, -12));
  k.tone(TONE.dark);
  for (const s of [-1, 1]) k.add(box(16, 1.2, 16), T(s * 40, -0.6, -15), "fine");                          // Füßchen
  k.add(box(3, 11, 6), T(-PW / 2 - 1.5, 72, -13), "mid");                                                  // Öse für die Trageschlaufe
  k.segs([-PW / 2 - 3.03, 68.5, -14.5, -PW / 2 - 3.03, 75.5, -14.5, -PW / 2 - 3.03, 68.5, -11.5, -PW / 2 - 3.03, 75.5, -11.5]);
  const wheelX = PW / 2 - 3.5;
  k.add(cyl(7, 5, 48), T(wheelX, 58, -23.5), "mid");                                                     // Lautstärkerad in der Rückschale
  for (let i = -6; i <= 6; i++) {
    const a = i * Math.PI / 18, x = wheelX + 7 * Math.cos(a), y = 58 + 7 * Math.sin(a);
    k.outline([x, y, -25.9, x, y, -21.1]);
    k.real(cyl(0.3, 4.7, 8), T(x, y, -23.5));
  }
  k.tone(TONE.metal, "metal").add(new THREE.CylinderGeometry(2.6, 2.6, 1.6, 20), T(52, PH + 0.8, -24), "fine");                      // Kopfhörerbuchse, hinter den Tasten
  for (const s of [-1, 1]) { // Führungsstifte, Tonwelle, Lager der Mitnehmer
    k.add(cyl(1, CAV - 2.5, 16), T(s * 13.1, CY + Y(362), -CAV / 2 - 1.25), "fine").add(cyl(0.7, CAV - 2, 12), T(s * 22.5, CY + Y(372), -CAV / 2 - 1), "fine")
      .add(cyl(4.2, 1, 28), T(s * X(GEO.R[0]), CY + Y(176), -CAV + 0.5), "fine");
  }
  group.add(k.build());

  const spindles = [-1, 1].map((s) => { // Mitnehmer mit drei Flügeln, drehen mit der Spule
    const kit = new Kit().tone(TONE.spindle).add(cyl(2.1, 7, 20), T(0, 0, 3.5), "fine");
    kit.tone(TONE.metal, "metal").real(cyl(1.05, 0.35), T(0, 0, 7.17)).tone(TONE.spindle);
    for (let i = 0; i < 3; i++) kit.add(box(0.9, 1.7, 5.5), spoke((i * TAU) / 3, 2.6, 4), "fine");
    const g = kit.build();
    g.position.set(s * X(GEO.R[0]), CY + Y(176), -CAV + 1);
    group.add(g);
    return g;
  });

  const head = new Kit()
    .tone(TONE.head, "metal").add(box(9, 7, 7), T(0, 0, 0), "mid", 28, boxR(9, 7, 7, 0.8)).add(box(6, 5, 6), T(-13, -1, 0), "fine")
    .tone(TONE.shell, "matte").add(cyl(3.2, 8, 28), T(14, 0.3, 0)).tone(TONE.metal, "metal").add(cyl(1.1, 9, 12), T(14, 0.3, 0), "fine")
    .segs([0, 0.8, 3.55, 0, 3.5, 3.55], "orange").build();
  head.position.set(0, HEAD0, REST_Z);
  group.add(head);

  // Klappe: Drehpunkt unten vorn; z < 0 liegt im Schacht
  const dk = new Kit().tone(TONE.door), frame = rrm(new THREE.Shape(), -58, 0.3, 58, 76.5, 3);
  const windowEdge = (w) => {
    w.moveTo(-21, 7.5); w.lineTo(-47.5, 7.5); w.lineTo(-47.5, 62); w.quadraticCurveTo(-47.5, 64, -45.5, 64);
    w.lineTo(45.5, 64); w.quadraticCurveTo(47.5, 64, 47.5, 62); w.lineTo(47.5, 7.5); w.lineTo(21, 7.5);
    return w;
  };
  const opening = (w) => { // Fenster mit Ausschnitt für den Tonkopf
    windowEdge(w); w.lineTo(21, 1.4); w.lineTo(-21, 1.4); w.closePath();
    return w;
  };
  frame.holes.push(opening(new THREE.Path()));
  dk.add(ext(frame, 1.5), T(0, 0, -1.5), "mid", 28, extR(holed(rrm(new THREE.Shape(), -58, 0.3, 58, 76.5, 3), [opening(new THREE.Path())]), 1.5, 0.35)).loop(rrm(new THREE.Shape(), -58, 0.3, 58, 76.5, 3).getPoints(8), 0, "heavy");
  for (const s of [-1, 1]) {
    dk.add(box(35, 4, 13), T(s * 39.5, 2, REST_Z), "fine").add(box(3, 66, 13), T(s * 52.5, 33, REST_Z), "fine")
      .tone(TONE.metal, "metal").add(cylX(1.3, 12, 14), T(s * 42, 0.2, 0.5), "fine").tone(TONE.door);
    for (const y of [-1, 1.4]) dk.outline([s * 36, y, 1.05, s * 48, y, 1.05]);
  }
  // Helle Blende mit Zählwerk, beidseitige Griffmulden neben der Scheibe.
  dk.tone("#d3cfc2").add(box(113, 9.4, 0.5), T(0, 70.6, 0.25), "mid", 28, boxR(113, 9.4, 0.5, 0.32));
  dk.tone("#171715", "matte").add(box(16, 7.2, 0.5), T(41, 70.5, 0.75), "mid", 28, boxR(16, 7.2, 0.5, 0.3));
  for (const x of [-53.4, 53.4]) {
    dk.tone("#171715", "matte").real(boxR(6.2, 43, 0.6, 0.4), T(x, 35.5, 0.26));
    dk.tone("#454440");
    for (let y = 16; y <= 55; y += 2.6) {
      dk.outline([x - 2.5, y, 0.03, x + 2.5, y, 0.03]);
      dk.real(cylX(0.63, 5.6, 10), T(x, y, 0.52));
    }
  }
  // Eingefasste Scheibe mit schmaler Metallkante, unten offen für den Tonkopf.
  dk.outline([-49.2, 6, 0.02, -22.6, 6, 0.02, 22.6, 6, 0.02, 49.2, 6, 0.02, -49.2, 6, 0.02, -49.2, 65.6, 0.02, 49.2, 6, 0.02, 49.2, 65.6, 0.02, -49.2, 65.6, 0.02, 49.2, 65.6, 0.02]);
  const seal = windowEdge(new THREE.Shape());
  seal.lineTo(21, 6.1); seal.lineTo(48.9, 6.1); seal.lineTo(48.9, 62);
  seal.quadraticCurveTo(48.9, 65.4, 45.5, 65.4); seal.lineTo(-45.5, 65.4); seal.quadraticCurveTo(-48.9, 65.4, -48.9, 62);
  seal.lineTo(-48.9, 6.1); seal.lineTo(-21, 6.1); seal.closePath();
  dk.tone("#a5a197", "metal").real(extR(seal, 0.55, 0.21, 8), T(0, 0, -0.04));
  for (const s of [-1, 1]) panelScrew(dk, s * 54.2, 3.8, s * 1.1);
  // Spulenzeichen der Oberfläche (i-reel).
  const panelZ = 0.53;
  dk.segs(circleSegs(-49, 70.6, 2.8, panelZ), "orange").segs(circleSegs(-49, 70.6, 0.84, panelZ, 16), "accent");
  for (let i = 0; i < 6; i++) {
    const a = i * TAU / 6, x = -49 + 1.8 * Math.sin(a), y = 70.6 + 1.8 * Math.cos(a);
    dk.segs([x, y, panelZ, x, y, panelZ], "orange");
  }
  nameplate(dk, panelZ);
  dk.tone(TONE.dark).add(cyl(1.7, 0.42), T(28, 70.5, 0.7), "fine");
  dk.tone("#641d0b", "gloss").real(cyl(1.22, 0.16), T(28, 70.5, 0.99));
  const door = dk.build(), pane = litOnly(new THREE.Mesh(new THREE.ShapeGeometry(opening(new THREE.Shape()), 6), GLASS));
  for (let i = 0, at = pane.geometry.attributes.position, uv = pane.geometry.attributes.uv; i < at.count; i++) uv.setXY(i, (at.getX(i) + 47.5) / 95, (at.getY(i) - 1.4) / 62.6);
  pane.position.z = -0.75;
  door.add(pane);
  const setCounter = counter(door);
  const lamp = new THREE.Mesh(new THREE.CircleGeometry(1.22, 24), new THREE.MeshBasicMaterial({ color: ORANGE }));
  lamp.position.set(28, 70.5, 1.1);
  door.add(lamp);
  door.position.set(0, DOOR_Y, 0);
  const ground = contactShadow(176, 78);
  ground.position.set(4, -1.22, -17);
  group.add(door, ground);

  // Fünf Tasten oben auf dem Gehäuse; ihr Zeichen steht darunter auf der Front. Jede hat eine unsichtbare Klickfläche über Taste und Zeichen.
  const keys = {}, hits = [];
  KEY_NAMES.forEach((name, i) => {
    const x = -43.2 + i * 21.6, y0 = PH + 2, kit = new Kit().tone(name === "play" ? ORANGE : TONE.dark, "gloss").add(box(18, 7, 10), null, "mid", 28, boxR(18, 7, 10, 0.9));
    for (const zz of [-2.5, 0, 2.5]) {
      kit.outline([-6, 3.53, zz, 6, 3.53, zz]);
      kit.real(cylX(0.32, 12, 10), T(0, 3.5, zz));
    }
    const g = kit.build(), up = ICONS[name] ? fatLines(iconSegs(ICONS[name], x, 91.3), LM.mid) : new THREE.Group();
    const down = name === "play" ? fatLines(iconSegs(ICONS.pause, x, 91.3), LM.orange) : null;
    const focus = fatLines([x - 5, 88.4, z, x + 5, 88.4, z], LM.orange);                                 // Marke für den Tastaturfokus
    const hit = new THREE.Mesh(new THREE.PlaneGeometry(21, 17), HIT);
    g.position.set(x, y0, -12);
    hit.position.set(x, 93.5, 0.3);
    hit.userData.key = name;
    focus.visible = false;
    if (down) { down.visible = false; group.add(down); }
    group.add(g, up, focus, hit);
    hits.push(hit);
    keys[name] = { group: g, y0, x, up, down, focus, press: 0, target: 0 };
  });
  let rateText = null;
  /** Schreibt das Tempo ("1×", "1,25×") unter die Tempo-Taste. */
  function setRate(label) {
    if (rateText) dispose(rateText);
    rateText = new Kit().text(label, keys.rate.x, 89.8, 3, { align: "center", w: "mid", z }).build();
    group.add(rateText);
  }
  return { group, door, head, spindles, keys, hits, setRate, setCounter, lamp };
}

/* ───────── Bandsalat: Folge ohne Audio ───────── */

const RIBBON = solid({ roughness: 0.29, metalness: 0.28, side: THREE.DoubleSide });
const PAPER_BOTH = paperOnly(new THREE.MeshBasicMaterial({ color: "#edeae4", side: THREE.DoubleSide, polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1 }));

/** Eine Fläche für alle sichtbaren Abschnitte des Bands. Die Indizes überspringen
 * die Stücke, die zwischen zwei Schlaufen in der Kassette bleiben. */
function makeSpill() {
  const group = new THREE.Group(), shade = contactShadow(188, 120);
  shade.position.set(6, GROUND + 0.01, 61);
  const floor = litOnly(new THREE.Mesh(new THREE.PlaneGeometry(210, 140).rotateX(-Math.PI / 2),
    realOnly(new THREE.ShadowMaterial({ opacity: 0.2, depthWrite: false }))));
  floor.receiveShadow = true;
  floor.position.set(0, GROUND, 70);
  group.visible = false;
  const samples = 3;
  let simulation, geo, lines, edges, fill, body;
  const p = new THREE.Vector3(), tangent = new THREE.Vector3(), normal = new THREE.Vector3(), axis = new THREE.Vector3();

  function prepare(random) {
    simulation = createSpill(random);
    const index = [];
    let count = 0;
    for (const l of simulation.loops) {
      l.curve = new THREE.CatmullRomCurve3(l.points.map(() => new THREE.Vector3()), false, "catmullrom");
      l.steps = (l.points.length - 1) * samples;
      for (let i = 0; i < l.steps; i++) {
        const a = 2 * (count + i);
        index.push(a, a + 1, a + 3, a, a + 3, a + 2);
      }
      count += l.steps + 1;
    }
    if (geo) {
      geo.dispose();
      edges.geometry.dispose();
      group.clear();
    }
    geo = new THREE.BufferGeometry();
    geo.setIndex(index);
    for (const name of ["position", "normal"]) geo.setAttribute(name, new THREE.BufferAttribute(new Float32Array(count * 6), 3).setUsage(THREE.DynamicDrawUsage));
    tinted(geo, TONE.tape);
    fill = new THREE.Mesh(geo, PAPER_BOTH);
    body = new THREE.Mesh(geo, RIBBON);
    body.castShadow = body.receiveShadow = true;
    edges = fatLines(new Float32Array(count * 12), LM.cut.mid);
    lines = edges.geometry.attributes.iA.data.setUsage(THREE.DynamicDrawUsage);
    fill.frustumCulled = body.frustumCulled = false;
    group.add(fill, body, edges, shade, floor);
    relight();
  }
  function relight() {
    if (!geo) return;
    fill.visible = edges.visible = showPaper();
    body.visible = showReal();
  }
  RELIT.push(relight);

  function play(seconds) {
    simulation.advance(seconds);
    const pos = geo.attributes.position, nor = geo.attributes.normal;
    let j = 0, k = 0;
    for (const { active, points, width, curve, steps } of simulation.loops) {
      if (!active) break;
      // Kleine Knicke zwischen den Kontaktpunkten des Lösers ausrunden.
      for (let i = 0; i < points.length; i++) {
        const q = curve.points[i].copy(points[i]);
        if (i && i < points.length - 1) q.multiplyScalar(0.5).addScaledVector(points[i - 1], 0.25).addScaledVector(points[i + 1], 0.25);
      }
      for (let i = 0; i <= steps; i++, j += 2) {
        const a = Math.min(points.length - 2, Math.floor(i / samples));
        curve.getPoint(i / steps, p);
        curve.getTangent(i / steps, tangent);
        axis.lerpVectors(width[a], width[a + 1], i / samples - a);
        axis.addScaledVector(tangent, -axis.dot(tangent)).normalize();
        normal.crossVectors(axis, tangent);
        axis.multiplyScalar(WIDTH / 2);
        pos.setXYZ(j, p.x - axis.x, p.y - axis.y, p.z - axis.z);
        pos.setXYZ(j + 1, p.x + axis.x, p.y + axis.y, p.z + axis.z);
        nor.setXYZ(j, normal.x, normal.y, normal.z);
        nor.setXYZ(j + 1, normal.x, normal.y, normal.z);
        if (!i) continue;
        for (let side = 0; side < 2; side++) {
          const offset = (j + side) * 3;
          for (let d = 0; d < 3; d++) lines.array[k++] = pos.array[offset - 6 + d];
          for (let d = 0; d < 3; d++) lines.array[k++] = pos.array[offset + d];
        }
      }
    }
    geo.setDrawRange(0, k / 2);
    edges.geometry.instanceCount = k / 6;
    pos.needsUpdate = nor.needsUpdate = lines.needsUpdate = true;
    shade.material.opacity = 0.44 * clamp((seconds - 0.48) * 3, 0, 1);
    floor.material.opacity = 0.14 * clamp((seconds - 0.5) * 4, 0, 1);
    group.visible = k > 0;
  }
  return {
    group, prepare, play,
    hide() {
      group.visible = false;
      group.position.set(0, 0, 0);
      group.scale.setScalar(1);
    },
    retract(t) {
      if (!group.visible) return;
      group.scale.setScalar(1 - t);
      group.position.set(0, (78 + 38 * (1 - t)) * t, 19 * t);
      shade.material.opacity = floor.material.opacity = 0;
      if (t >= 1) this.hide();
    },
  };
}

/* ───────── Bühne und Standbilder ───────── */

const SHOTS = {
  rest: { yaw: 0.18, pitch: 0.2, zoom: 1.055, x: 2, y: 50 },     // auch über den Tastenkappen bleibt etwas Luft
  insert: { yaw: 0.34, pitch: 0.34, zoom: 1.55, x: 0, y: 72 },    // schräg von oben, Platz über der offenen Klappe
  stall: { yaw: 0.19, pitch: 0.17, zoom: 1.09, x: 2, y: 50 },     // etwas Spielraum für die ruckenden Tasten
  burst: { yaw: 0.32, pitch: 0.22, zoom: 1.72, x: -4, y: 67 },
  spill: { yaw: 0.26, pitch: 0.28, zoom: 1.54, x: -5, y: 31 },
};
const CLOSE = { yaw: 0, pitch: 0.02, zoom: 0.66, x: 0, y: CY };   // zusammengeklapptes Deck: nur die Kassette, gerade von vorn
const SHOT_KEYS = ["yaw", "pitch", "zoom", "x", "y"];
const SNAP_W = 960, SNAP_H = 600, SNAP_MM = 101.2;                // Standbild: Breite in Pixeln und in Millimetern
const SHOW_FOV = 11, SHOW_PAD = 1.2, SHOW_YAW = 0.42, SHOW_PITCH = 0.3;   // Schaustück: Brennweite, Rand um das Standbild, größte Neigung
const RISE_IN = RISE + 30;                                        // so hoch über dem Schachtboden kommt die Kassette beim Einlegen an: frei über Klappe und Tasten
const POUR_MS = 4600;                                             // so lange steigt das Material beim Einschalten hoch
const LIST_Z = 60;                                                // Abstand der Listen-Ebene vor der Front des Spielers
const LANE = 70;                                                  // so viel näher zur Kamera fliegt die neue Kassette beim Wechsel
const FLAT = 0.05;                                                // Dicke der Kassette beim Abheben und Landen in der Liste
const thick = (x) => { const c = clamp(x, 0, 1); return FLAT + (1 - FLAT) * c * c * (3 - 2 * c); };
const calm = () => window.matchMedia("(prefers-reduced-motion: reduce)").matches;

/**
 * Baut Bühne und Standbild-Kamera. Liefert null, wenn kein WebGL 2 zu haben ist.
 * snapshot(info, p) → Bild der Kassette als data-URL; stage → die Bühne für das Deck.
 */
export function createTape3d() {
  const shared = [PAPERS, LITS, LAMPS, RELIT, AFTER_LOAD].map((list) => [list, list.length]);   // ab hier gehören neue Einträge diesem Modell
  const canvas = document.createElement("canvas");
  canvas.className = "stage";
  canvas.setAttribute("aria-hidden", "true");
  if (!canvas.getContext("webgl2", { antialias: true, alpha: true })) return null;
  let renderer;
  try {
    renderer = new THREE.WebGLRenderer({ canvas, antialias: true, alpha: true });
  } catch {
    return null;
  }
  renderer.outputColorSpace = THREE.LinearSRGBColorSpace;
  renderer.setClearColor(0xffffff, 0);
  renderer.shadowMap.enabled = true;            // wirkt nur in der Material-Ansicht; sonst wirft kein Licht Schatten
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  const rooms = [];                             // [Renderer, Szene] aller Bilder, für die Spiegelung
  const envs = new Map();

  /* Standbilder: eine eigene Kassette, gerade von vorn, in ein Zwischenbild gezeichnet und ausgelesen */
  const snapScene = new THREE.Scene(), snapTape = makeCassette();
  const snapCamera = new THREE.OrthographicCamera(-SNAP_MM / 2, SNAP_MM / 2, (SNAP_MM / 2) * (SNAP_H / SNAP_W), (-SNAP_MM / 2) * (SNAP_H / SNAP_W), 1, 400);
  snapCamera.position.set(0, 0, 200);
  snapScene.add(snapTape.group, ...lamps(0, 0, 0, 70));
  rooms.push([renderer, snapScene]);
  const target = new THREE.WebGLRenderTarget(SNAP_W, SNAP_H, { samples: 4 });
  const pixels = new Uint8Array(SNAP_W * SNAP_H * 4), flat = document.createElement("canvas");
  flat.width = SNAP_W; flat.height = SNAP_H;
  const flatCtx = flat.getContext("2d");
  const shots = new Map();                    // fertige Bilder, damit Neuzeichnen einer Ansicht nichts kostet

  function snapshot(info, p) {
    const key = JSON.stringify([lit, info.no, info.category, info.date, info.length, info.type, Math.round(clamp(Number.isFinite(p) ? p : 0, 0, 1) * 500)]);
    if (shots.has(key)) return shots.get(key);
    snapTape.setInfo(info);
    snapTape.setTape(p);
    RES.value.set(SNAP_W, SNAP_H);
    FILL_BOX.value.set(-42, 42);
    PXR.value = 1;
    const level = FILL.value;                 // ein Standbild ist immer ganz Zeichnung oder ganz Material, auch mitten im Übergang
    FILL.value = lit ? 1 : 0;
    relight();
    renderer.setRenderTarget(target);
    renderer.clear();
    renderer.render(snapScene, snapCamera);
    FILL.value = level;
    relight();
    renderer.readRenderTargetPixels(target, 0, 0, SNAP_W, SNAP_H, pixels);
    renderer.setRenderTarget(null);
    const image = flatCtx.createImageData(SNAP_W, SNAP_H), out = image.data, row = SNAP_W * 4;
    for (let y = 0; y < SNAP_H; y++) { // auf den Kopf gestellt gelesen; Kanten sind mit Alpha vormultipliziert
      const from = (SNAP_H - 1 - y) * row, to = y * row;
      for (let i = 0; i < row; i += 4) {
        const a = pixels[from + i + 3], f = a > 0 && a < 255 ? 255 / a : 1;
        out[to + i] = pixels[from + i] * f; out[to + i + 1] = pixels[from + i + 1] * f; out[to + i + 2] = pixels[from + i + 2] * f; out[to + i + 3] = a;
      }
    }
    flatCtx.putImageData(image, 0, 0);
    wake();
    if (shots.size >= 120) shots.delete(shots.keys().next().value);
    shots.set(key, flat.toDataURL("image/png"));
    return shots.get(key);
  }

  /* Bühne: der Spieler, die eingelegte Kassette und eine zweite Kassette für den Flug zurück ins Fach */
  const scene = new THREE.Scene(), camera = new THREE.PerspectiveCamera(10, 1.6, 100, 4000);   // lange Brennweite: wenig Verzerrung abseits der Bildmitte
  const player = makePlayer(), tape = makeCassette(lineSet()), ghost = makeCassette(lineSet()), probe = new THREE.Object3D();
  scene.add(player.group, ghost.group, ...lamps(0, 48, -8, 105));
  rooms.push([renderer, scene]);
  player.door.add(tape.group, probe);
  let spill = makeSpill(), ghostSpill = makeSpill();
  player.group.add(spill.group, ghostSpill.group);
  tape.group.position.set(0, REST_Y, REST_Z);
  tape.group.visible = false;
  ghost.group.visible = false;

  const cam = { ...SHOTS.rest }, look = { p: 0, aL: 0, aR: 0, offL: 0, offR: 0 }, tweens = [];
  let shot = SHOTS.rest, fit = 600, owner = null, host = null, info = null, floating = false, loaded = false, mute = false;   // mute: Folge ohne Audio
  let gen = 0, ghostGen = 0, pendingIn = null, pendingOut = null, raf = 0, last = 0, rateShown = null;

  const hostRect = () => {
    const r = host?.isConnected ? host.getBoundingClientRect() : null;
    return r && r.width > 0 && r.height > 0 ? r : null;
  };

  function aim(view) {
    const dist = fit * view.zoom, at = new THREE.Vector3(view.x, view.y, -8);
    camera.position.set(at.x + dist * Math.sin(view.yaw) * Math.cos(view.pitch), at.y + dist * Math.sin(view.pitch), at.z + dist * Math.cos(view.yaw) * Math.cos(view.pitch));
    camera.lookAt(at);
    camera.updateMatrixWorld();
  }

  /**
   * Stellt die Kamera. Im Deck zeigt das Canvas genau den Spieler. Schwebend liegt es über dem ganzen Fenster: Der Ausschnitt
   * wird dann so erweitert, dass der Spieler weiter genau im Deck steht und die Kassette quer über die Seite fliegen kann.
   */
  function frame() {
    let view = cam, boost = 1;
    const r = floating ? hostRect() : null;
    player.group.visible = Boolean(r) || !floating;   // ohne Deck im Fenster gibt es keinen Platz für den Spieler
    if (r) {
      camera.aspect = r.width / r.height;
      camera.setViewOffset(r.width, r.height, -r.left, -r.top, window.innerWidth, window.innerHeight);
    } else {
      if (canvas.clientWidth && canvas.clientHeight && !floating) camera.aspect = canvas.clientWidth / canvas.clientHeight;
      camera.clearViewOffset();
      camera.updateProjectionMatrix();
      // Klappt das Deck beim Lesen zusammen, schrumpft das Canvas per CSS: Die Kamera rückt an die Kassette, die Striche werden kräftiger.
      const scale = !floating && canvas.clientWidth ? clamp(canvas.getBoundingClientRect().width / canvas.clientWidth, 0.15, 1) : 1;
      const c = clamp((1 - scale) / 0.6, 0, 1), e = c * c * (3 - 2 * c);
      if (e > 0) view = Object.fromEntries(SHOT_KEYS.map((key) => [key, cam[key] + (CLOSE[key] - cam[key]) * e]));
      boost = 1 / Math.pow(scale, 0.62);
    }
    const tan = Math.tan((camera.fov * Math.PI) / 360);
    fit = Math.max(106 / 2 / tan, 140 / 2 / (tan * camera.aspect));
    aim(view);
    renderer.getDrawingBufferSize(RES.value);
    FILL_BOX.value.set(-4, 110);              // Gefäß der Bühne: vom Boden des Spielers bis über die Tasten
    PXR.value = boost;
  }

  function paint() {
    player.setCounter(loaded ? look.p : 0);
    player.lamp.visible = loaded && player.keys.play.down.visible;
    tape.setTape(look.p);
    tape.setSpin(look.aL + look.offL, look.aR + look.offR);
    player.spindles[0].rotation.z = (-(look.aL + look.offL) * Math.PI) / 180;
    player.spindles[1].rotation.z = (-(look.aR + look.offR) * Math.PI) / 180;
    for (const key of Object.values(player.keys)) key.group.position.y = key.y0 - 2.4 * key.press;
    renderer.render(scene, camera);
  }
  const draw = () => { frame(); paint(); };

  /* Zeichnet, solange sich etwas bewegt: Kamera unterwegs, Taste im Hub, ein Ablauf aktiv. */
  function step(now) {
    raf = 0;
    // Beim Bandsalat muss die Kamera auch bei ausgelassenen Bildern mit dem Band Schritt halten.
    const dt = clamp((now - last) / 1000, 0, mute && loaded ? 0.25 : 0.05);
    last = now;
    let moving = floating;
    const f = calm() ? 1 : 1 - Math.exp(-dt / 0.28);
    for (const key of SHOT_KEYS) {
      const d = shot[key] - cam[key];
      if (Math.abs(d) > 0.0015) { cam[key] += d * f; moving = true; } else cam[key] = shot[key];
    }
    for (const key of Object.values(player.keys)) {
      const d = key.target - key.press;
      if (Math.abs(d) > 0.01) { key.press += d * (1 - Math.exp(-dt / 0.03)); moving = true; } else key.press = key.target;
    }
    frame();
    for (const tw of [...tweens]) { // Abläufe rechnen mit der Kamera dieses Bildes
      const t = tw.alive() ? clamp((now - tw.t0) / tw.ms, 0, 1) : -1;
      if (t >= 0) tw.run(t * t * (3 - 2 * t), t);
      if (t < 0 || t >= 1) { tweens.splice(tweens.indexOf(tw), 1); tw.done(t >= 1); }
    }
    paint();
    if ((moving || tweens.length) && !raf && canvas.isConnected) raf = requestAnimationFrame(step);
  }
  function wake() {
    if (raf || !canvas.isConnected) return;
    last = performance.now();
    raf = requestAnimationFrame(step);
  }
  /** Läuft ms Millisekunden; endet vorzeitig mit false, sobald alive() nicht mehr gilt. */
  const tween = (ms, alive, run) => new Promise((done) => { tweens.push({ t0: performance.now(), ms, alive, run, done }); wake(); });
  const clunk = (mm, alive) => tween(190, alive, (e, t) => { player.group.position.y = -mm * Math.sin(Math.PI * t); });

  function resize() {
    const w = floating ? window.innerWidth : canvas.clientWidth, h = floating ? window.innerHeight : canvas.clientHeight;
    if (!w || !h) return;
    renderer.setPixelRatio(Math.min(2, window.devicePixelRatio || 1));
    renderer.setSize(w, h, false);
    draw();
  }
  const sizes = new ResizeObserver(resize), onWindow = () => { if (floating) resize(); };
  sizes.observe(canvas);
  window.addEventListener("resize", onWindow);

  /** Canvas über das ganze Fenster legen, damit die Kassette frei fliegen kann. */
  function float() {
    if (floating) return;
    floating = true;
    canvas.classList.add("is-floating");
    document.body.append(canvas);
    resize();
  }
  /** Canvas zurück ins Deck, sobald kein Flug mehr läuft; das Bild im Deck ändert sich dabei nicht. */
  function dock() {
    if (pendingIn || pendingOut) return;
    floating = false;
    canvas.classList.remove("is-floating");
    if (host?.isConnected) host.append(canvas); else canvas.remove();
    resize();
  }

  /** Lage einer Kassette, die flach zur Kamera genau das Rechteck rect im Fenster füllt (wie ihr Standbild in der Liste). */
  function poseAt(rect) {
    player.group.updateMatrixWorld(true);
    // Die Ebene der Liste liegt vor dem Spieler samt offener Klappe: Liegt ein Fach im Fenster dort, wo der Spieler steht, fliegt die Kassette vor ihm vorbei und landet vor ihm, nicht in ihm.
    const depth = new THREE.Vector3(0, CY, LIST_Z).applyMatrix4(player.group.matrixWorld).project(camera).z;
    const at = (x, y) => new THREE.Vector3((x / window.innerWidth) * 2 - 1, 1 - (y / window.innerHeight) * 2, depth).unproject(camera);
    const centre = at(rect.left + rect.width / 2, rect.top + rect.height / 2), edge = at(rect.left + rect.width, rect.top + rect.height / 2);
    return { pos: centre, quat: camera.quaternion.clone(), scale: (centre.distanceTo(edge) * 2) / SNAP_MM };
  }
  /** Lage in der Klappe, rise Millimeter über dem Schachtboden; open rechnet mit der offenen Klappe. */
  function doorPose(rise, open) {
    const keep = player.door.rotation.x;
    if (open) player.door.rotation.x = OPEN;
    probe.position.set(0, REST_Y + rise, REST_Z);
    player.group.updateMatrixWorld(true);
    const pose = { pos: probe.getWorldPosition(new THREE.Vector3()), quat: probe.getWorldQuaternion(new THREE.Quaternion()), scale: 1 };
    player.door.rotation.x = keep;
    return pose;
  }
  /** Flugbahn von a nach b: im Bogen zur Kamera hin, dabei leicht gedreht (turn = 1 oder −1). */
  function place(model, a, b, e, arc, turn, depth, lane = 0, hop = 7) {
    const group = model.group;
    group.position.lerpVectors(a.pos, b.pos, e).addScaledVector(camera.getWorldDirection(new THREE.Vector3()), -(20 + lane) * arc);
    group.position.y += hop * arc;
    group.quaternion.slerpQuaternions(a.quat, b.quat, e);
    group.rotateY(turn * 0.55 * arc);
    group.rotateZ(-turn * 0.09 * arc);
    group.scale.setScalar(a.scale + (b.scale - a.scale) * e);
    model.setDepth(depth);
  }
  function seat(rise) {
    player.door.add(tape.group);
    tape.group.position.set(0, REST_Y + rise, REST_Z);
    tape.group.quaternion.identity();
    tape.group.scale.setScalar(1);
    tape.setDepth(1);
  }

  function unhook(node) {
    node.querySelector?.(".well")?.classList.remove("has-3d");
    node.classList?.remove("is-3d");
    if (node.deck) { node.deck.onPaint = null; node.deck.pointer = null; node.deck.keyAt = null; }
  }

  function onPaint(p, aL, aR, flags) {
    look.p = p; look.aL = aL; look.aR = aR;
    for (const [name, key] of Object.entries(player.keys)) { // gedrückt: unter dem Zeiger, Play im Lauf, Spultaste beim Spulen
      key.target = flags.press === name || (name === "play" && flags.playing) || (name === "rew" && flags.hold < 0) || (name === "ff" && flags.hold > 0) ? 1 : 0;
      key.focus.visible = flags.focus === name;
    }
    player.keys.play.up.visible = !flags.playing;
    player.keys.play.down.visible = Boolean(flags.playing);
    const rate = flags.rate ?? "1×";
    if (rate !== rateShown) {
      rateShown = rate;
      player.setRate(rate);
    }
    tape.setFast(flags.fast);
    wake();
  }

  /** Rechnet den Zeiger auf die Vorderseite der Kassette um: [x, y] in Einheiten der Zeichnung (640 × 400). */
  function pointer(event) {
    if (!loaded || floating) return [-1e6, -1e6];
    const box = canvas.getBoundingClientRect(), ray = new THREE.Raycaster();
    ray.setFromCamera(new THREE.Vector2(((event.clientX - box.left) / box.width) * 2 - 1, -((event.clientY - box.top) / box.height) * 2 + 1), camera);
    player.group.updateMatrixWorld(true);
    const inverse = tape.group.matrixWorld.clone().invert();
    const origin = ray.ray.origin.clone().applyMatrix4(inverse), dir = ray.ray.direction.clone().transformDirection(inverse);
    if (Math.abs(dir.z) < 1e-6) return [-1e6, -1e6];
    const t = (6 - origin.z) / dir.z;
    return [(origin.x + dir.x * t) / S + 320, 200 - (origin.y + dir.y * t) / S];
  }

  /** Welche Taste des Spielers unter dem Zeiger liegt: "rew", "play", "ff", "rate", "eject" oder null. */
  function keyAt(event) {
    if (floating) return null;
    const box = canvas.getBoundingClientRect(), ray = new THREE.Raycaster();
    if (!box.width || !box.height) return null;
    ray.setFromCamera(new THREE.Vector2(((event.clientX - box.left) / box.width) * 2 - 1, -((event.clientY - box.top) / box.height) * 2 + 1), camera);
    player.group.updateMatrixWorld(true);
    return ray.intersectObjects(player.hits)[0]?.object.userData.key ?? null;
  }

  /** Bandsalat ohne Bewegung mit offener Klappe und abgesenktem Tonkopf. */
  function jammed() {
    const play = player.keys.play;
    play.target = play.press = 0;
    play.up.visible = true;
    play.down.visible = false;
    tape.setFast(false);
    player.door.rotation.x = JAM_ANGLE;
    player.head.position.y = HEAD0;
    spill.play(SPILL_SECONDS);
    shot = SHOTS.spill;
  }
  /** Endzustand ohne Bewegung: Kassette liegt drin, Klappe zu, Tonkopf am Band; bei einer Folge ohne Audio der Bandsalat. */
  function settle() {
    gen++;
    pendingIn = null;
    loaded = true;
    tape.group.visible = true;
    seat(0);
    player.door.rotation.x = 0;
    player.head.position.y = HEAD0 + HEAD_UP;
    player.group.position.set(0, 0, 0);
    player.group.rotation.z = 0;
    player.group.scale.set(1, 1, 1);
    shot = SHOTS.rest;
    spill.hide();
    if (mute) jammed();
    Object.assign(cam, shot);
    dock();
    wake();
  }
  /** Leerer Spieler mit offener Klappe, ohne Bewegung. */
  function clear() {
    gen++;
    pendingIn = null;
    loaded = false;
    tape.group.visible = false;
    player.door.rotation.x = OPEN;
    player.head.position.y = HEAD0;
    player.group.position.set(0, 0, 0);
    player.group.rotation.z = 0;
    player.group.scale.set(1, 1, 1);
    tape.setFast(false);
    spill.hide();
    wake();
  }

  /** Der rechte Wickel blockiert, der Antrieb versucht zweimal anzuziehen.
   * Nach einem kurzen Stillstand löst sich der Riegel. Alle Bewegungen hängen
   * an derselben Uhr, auch wenn der Renderer einzelne Bilder auslässt. */
  async function tangle(alive) {
    const play = player.keys.play, body = player.group, left = look.offL, right = look.offR;
    const release = 2.28, duration = release + SPILL_SECONDS;
    const smooth = (x) => { const u = clamp(x, 0, 1); return u * u * (3 - 2 * u); };
    const pull = (age) => age < 0 ? 0 : Math.exp(-age * 8) * Math.sin(age * 43);
    play.target = 1;
    play.up.visible = false;
    play.down.visible = true;
    if (!await tween(duration * 1000, alive, (_, progress) => {
      const t = progress * duration, s = t - release;
      const run = Math.min(t, 0.86) * 218;
      const strain = smooth((t - 0.83) / 1.14);
      const kick = pull(t - 0.86) + 1.5 * pull(t - 1.27) + 2.1 * pull(t - 1.73);
      const shake = strain * (1 - smooth((t - 1.97) / 0.12)) * Math.sin(83 * t);
      look.offR = right - run * 1.8 + 34 * kick + 4 * shake;
      look.offL = left - run - 95 * smooth((t - 0.86) / 0.28) - 168 * smooth((t - 1.27) / 0.34)
        - 315 * smooth((t - 1.73) / 0.36) + 14 * kick;

      // Erst nah an die stockenden Spulen, dann Platz über der Klappe für den Ausbruch.
      shot = s > 0.4 ? SHOTS.spill : t > 1.62 ? SHOTS.burst : SHOTS.stall;
      if (s < 0) {
        player.door.rotation.x = 0.035 * strain + 0.024 * Math.abs(kick) + 0.009 * shake;
        body.rotation.z = 0.021 * kick + 0.006 * shake;
        body.position.set(kick + 0.4 * shake, 0.65 * Math.abs(kick), 0);
        tape.group.position.y = REST_Y + 1.2 * Math.abs(kick);
        return;
      }

      play.target = 0;
      play.up.visible = true;
      play.down.visible = false;
      player.head.position.y = HEAD0 + HEAD_UP * (1 - smooth(s / 0.08));
      player.door.rotation.x = doorAngle(s);
      // Rückstoß um den Fuß des starren Gehäuses. Die Kassette hebt im Halter ab und setzt wieder auf.
      body.rotation.z = -0.052 * Math.exp(-8 * s) * Math.sin(26 * s);
      body.position.set(-1.6 * pull(s), 4.5 * Math.max(0, 1 - ((s - 0.095) / 0.095) ** 2), 0);
      tape.group.position.y = REST_Y + 7 * Math.exp(-7 * s) * Math.abs(Math.sin(16 * s));
      look.offL -= 1690 * (1 - Math.exp(-3.7 * s));
      tape.setFast(s < 0.48, false);
      spill.play(s);
    })) return;
    body.position.set(0, 0, 0);
    body.rotation.z = 0;
    tape.group.position.y = REST_Y;
    player.door.rotation.x = JAM_ANGLE;
  }

  const stage = {
    canvas,
    get owner() { return owner; },

    /** Setzt die Bühne in das Deck (Element von createPlayer) und beschriftet die Kassette nach cassetteInfo(). */
    attach(deckNode, label) {
      if (owner && owner !== deckNode) unhook(owner);
      owner = deckNode;
      host = deckNode.querySelector(".deck-tape");
      info = label;
      mute = deckNode.classList.contains("deck--empty");
      spill.hide();
      if (mute) spill.prepare(rng(seedOf(label?.no)));
      if (!floating) host?.append(canvas);
      deckNode.querySelector(".well")?.classList.add("has-3d");
      deckNode.classList.add("is-3d");
      tape.setInfo(label);
      look.p = 0; look.aL = 0; look.aR = 0; look.offL = 0; look.offR = 0;
      onPaint(0, 0, 0, { playing: false, hold: 0, fast: false });
      if (deckNode.deck) {
        deckNode.deck.onPaint = onPaint;
        deckNode.deck.pointer = pointer;
        deckNode.deck.keyAt = keyAt;
        deckNode.deck.repaint?.();
      }
      resize();
    },

    detach() {
      gen++; ghostGen++;
      pendingIn = null; pendingOut = null;
      if (owner) unhook(owner);
      owner = null; host = null;
      loaded = false; floating = false;
      ghost.group.visible = false;
      spill.hide();
      ghostSpill.hide();
      player.group.position.set(0, 0, 0);
      player.group.rotation.z = 0;
      player.group.scale.set(1, 1, 1);
      canvas.classList.remove("is-floating");
      canvas.remove();
    },

    settle,
    clear,
    /** Neu zeichnen, wenn sich die Größe des Decks auf dem Bildschirm geändert hat. */
    refresh: wake,

    /**
     * Einlegen: Die Kassette hebt als 3D-Körper von from ab (Rechteck ihres Standbilds im Fenster), fliegt über die offene Klappe,
     * fällt hinein, die Klappe schließt, der Tonkopf fährt ans Band, die Spule zieht es straff. landed läuft, sobald sie über der Klappe ist.
     * drift() liefert, wie viele Pixel das Deck noch von seinem Endplatz entfernt ist, solange der Beitrag hereinfährt.
     */
    async flyIn(from, ms, landed, drift) {
      if (calm() || !hostRect()) {
        settle();
        landed?.();
        return;
      }
      const my = ++gen, alive = () => my === gen, group = tape.group, entry = { landed, done: false };
      pendingIn = entry;
      float();
      loaded = false;
      shot = SHOTS.insert;
      if (Math.abs(drift?.() ?? 0) > 40) Object.assign(cam, SHOTS.insert);   // der Spieler fährt erst herein: Kamera steht schon, statt unterwegs zu schwenken
      player.head.position.y = HEAD0;
      spill.hide();
      scene.add(group);
      group.visible = true;
      const door0 = player.door.rotation.x;
      // Klappe federt auf. Beim Wechsel öffnet sie schon der Auswurf: Zwei Bewegungen an einer Klappe würden sie gegen die Kassette darin verschieben.
      if (!pendingOut) tween(480, alive, (e, t) => { player.door.rotation.x = door0 + (OPEN - door0) * (1 - Math.exp(-6 * t) * Math.cos(9 * t)); });
      const end = doorPose(RISE_IN, true);
      // Die Kassette zielt von Anfang an auf den Endplatz der Klappe; der Spieler fährt mit dem Beitrag darunter. Sonst flöge sie ihm erst nach rechts entgegen.
      const goal = () => {
        const dx = drift?.() ?? 0;
        if (!dx) return end;
        const v = end.pos.clone().project(camera);
        v.x -= (dx / window.innerWidth) * 2;
        return { pos: v.unproject(camera), quat: end.quat, scale: 1 };
      };
      frame();
      const lane = pendingOut ? LANE : 0;      // beim Wechsel fliegt sie über die ausgeworfene Kassette hinweg statt durch sie hindurch
      place(tape, poseAt(from), goal(), 0, 0, 1, FLAT);
      paint();                                  // sofort, damit die Kassette ihr Standbild in der Reihe ohne Lücke ablöst
      if (!await tween(ms, alive, (e, t) => place(tape, poseAt(from), goal(), e, Math.sin(Math.PI * t), 1, thick(t / 0.5), lane, 30))) return;   // gewinnt im Flug ihre Dicke; kommt im hohen Bogen von oben an, nicht seitlich durch die Klappe
      seat(RISE_IN);
      player.door.rotation.x = OPEN;
      entry.done = true;
      landed?.();
      if (!await tween(600, alive, (e, t) => {
        const u = Math.min(1, t / 0.8);
        group.position.y = REST_Y + RISE_IN * (1 - u * u) + (t > 0.8 ? 1.5 * Math.sin((Math.PI * (t - 0.8)) / 0.2) : 0);   // fällt und setzt unten kurz auf
      })) return;
      shot = SHOTS.rest;
      if (!await tween(400, alive, (e, t) => { player.door.rotation.x = OPEN * (1 - t * t); })) return;                // Klappe fällt zu
      loaded = true;
      clunk(1.3, alive);
      if (!await tween(240, alive, (e, t) => { player.head.position.y = HEAD0 + HEAD_UP * (e + 0.3 * Math.sin(Math.PI * t) * (1 - t)); })) return;
      const offL = look.offL, offR = look.offR;
      if (!await tween(380, alive, (e, t) => { look.offR = offR - 95 * e; look.offL = offL - 26 * e + 9 * Math.sin(Math.PI * t); })) return;
      if (pendingIn === entry) pendingIn = null;
      dock();
      if (mute) tangle(alive);
    },

    /**
     * Auswerfen: Die Klappe springt auf, die Kassette steigt heraus und fliegt als 3D-Körper auf to (Rechteck ihres Platzes im Fenster).
     * done läuft bei der Ankunft; dort übernimmt wieder das Standbild.
     */
    async flyOut(to, ms, done) {
      if (calm() || !tape.group.visible || !info || !hostRect()) {
        clear();
        done?.();
        return;
      }
      const my = ++ghostGen, alive = () => my === ghostGen, group = ghost.group, entry = { done };
      const finish = () => {
        if (pendingOut !== entry) return;
        pendingOut = null;
        group.visible = false;
        ghostSpill.hide();
        done?.();
        dock();
        wake();
      };
      pendingOut = entry;
      float();
      ghost.setInfo(info);
      ghost.setTape(look.p);
      ghost.setSpin(look.aL + look.offL, look.aR + look.offR);
      const door0 = player.door.rotation.x;
      [spill, ghostSpill] = [ghostSpill, spill]; // beim Auswurf auch mitten im Fall genau dieses Bild übernehmen
      clear();                                  // die eingelegte Kassette verschwindet, ihr Doppel fliegt
      player.door.rotation.x = door0;
      const home = hostRect();                  // wo das Deck beim Start steht
      const lift = (e) => { const pose = doorPose(RISE * e, false); group.position.copy(pose.pos); group.quaternion.copy(pose.quat); group.scale.setScalar(1); ghost.setDepth(1); };
      group.visible = true;
      frame();
      lift(0);
      paint();
      // Eine durchgehende Bewegung: Die Klappe ist offen, bevor die Kassette den Rand des Schachts erreicht; sie steigt gerade aus der
      // Klappe und steigt weiter, während der Flug übernimmt. Zur Seite geht es erst, wenn ihre Unterkante über der Klappe ist.
      const ease = (x) => { const c = clamp(x, 0, 1); return c * c * (3 - 2 * c); };
      if (!await tween(ms + 180, alive, (e, t) => {
        player.door.rotation.x = door0 + (OPEN - door0) * ease(t / 0.14);
        const f = clamp((t - 0.31) / 0.69, 0, 1), start = doorPose(RISE * 1.5 * ease((t - 0.04) / 0.42), false), now = hostRect();
        if (home && now) { // Fährt der Beitrag weg, löst sich die Kassette vom Spieler, sobald sie aus der Klappe ist: Ihr Startpunkt kehrt an seinen Platz im Fenster zurück, statt mitzufahren.
          const w = ease((t - 0.31) / 0.3), v = start.pos.project(camera);
          v.x -= (((now.left - home.left) / window.innerWidth) * 2) * w;
          v.y += (((now.top - home.top) / window.innerHeight) * 2) * w;
          v.unproject(camera);
        }
        place(ghost, start, poseAt(to), ease(f), Math.sin(Math.PI * f), -1, thick((1 - f) / 0.5));
        ghostSpill.retract(ease(t / 0.19));
      })) return;
      finish();
    },

    /** Beendet laufende Flüge sofort, damit ein neuer Wechsel von festen Plätzen ausgeht. */
    finishFlights() {
      if (pendingOut) {
        const entry = pendingOut;
        ghostGen++;
        pendingOut = null;
        ghost.group.visible = false;
        ghostSpill.hide();
        entry.done?.();
      }
      if (pendingIn) {
        const entry = pendingIn;
        settle();
        if (!entry.done) entry.landed?.();
      }
      dock();
    },
  };
  /* Schaustück: eine einzelne Kassette auf eigenem Canvas, die sich dem Zeiger zuneigt und beim Loslassen zurückfedert.
     In Ruhe steht sie genau wie ihr Standbild; das Canvas ragt um SHOW_PAD über das Bild hinaus, damit beim Kippen nichts abschneidet. */
  let show = null;
  function showpiece() {
    if (show) return show;
    const el = document.createElement("canvas");
    el.className = "k3-live";
    el.setAttribute("aria-hidden", "true");
    let gl;
    try {
      gl = new THREE.WebGLRenderer({ canvas: el, antialias: true, alpha: true });
    } catch {
      return null;
    }
    gl.outputColorSpace = THREE.LinearSRGBColorSpace;
    gl.setClearColor(0xffffff, 0);
    gl.shadowMap.enabled = true;
    gl.shadowMap.type = THREE.PCFSoftShadowMap;
    const model = makeCassette(lineSet()), room = new THREE.Scene(), eye = new THREE.PerspectiveCamera(SHOW_FOV, SNAP_W / SNAP_H, 50, 2000);
    eye.position.set(0, 0, (SNAP_MM * SHOW_PAD * (SNAP_H / SNAP_W)) / 2 / Math.tan((SHOW_FOV * Math.PI) / 360));
    room.add(model.group, ...lamps(0, 0, 0, 70));
    rooms.push([gl, room]);
    relight();
    const at = { x: 0, y: 0, vx: 0, vy: 0, tx: 0, ty: 0 };
    let loop = 0, then = 0;

    function render() {
      const w = el.clientWidth, h = el.clientHeight;
      if (!w || !h) return;
      const ratio = Math.min(2, window.devicePixelRatio || 1);
      if (gl.getPixelRatio() !== ratio) gl.setPixelRatio(ratio);
      const size = gl.getSize(new THREE.Vector2());
      if (size.x !== w || size.y !== h) gl.setSize(w, h, false);
      // Y vor X hält die obere Ecke bei diagonaler Neigung im Bild.
      model.group.rotation.set(-at.y * SHOW_PITCH, at.x * SHOW_YAW, -at.x * at.y * 0.04, "YXZ");
      const keepPx = PXR.value, keepRes = RES.value.clone();   // die Bühne teilt sich diese Werte mit dem Schaustück
      gl.getDrawingBufferSize(RES.value);
      FILL_BOX.value.set(-42, 42);            // Gefäß des Schaustücks: die Kassette samt Neigung
      PXR.value = 1;
      gl.render(room, eye);
      RES.value.copy(keepRes);
      PXR.value = keepPx;
    }
    function tick(now) {
      loop = 0;
      const dt = Math.min(0.04, (now - then) / 1000);
      then = now;
      let moving = false;
      for (const [p, v, t] of [["x", "vx", "tx"], ["y", "vy", "ty"]]) { // gedämpfte Feder: folgt dem Zeiger und wackelt kurz nach
        at[v] += ((at[t] - at[p]) * 150 - at[v] * 13) * dt;
        at[p] += at[v] * dt;
        if (Math.abs(at[t] - at[p]) > 0.0008 || Math.abs(at[v]) > 0.004) moving = true; else { at[p] = at[t]; at[v] = 0; }
      }
      render();
      if (moving) run();
    }
    function run() {
      if (loop || !el.isConnected) return;
      then = performance.now();
      loop = requestAnimationFrame(tick);
    }
    const area = new ResizeObserver(render);
    area.observe(el);

    show = {
      canvas: el,
      redraw: render,
      stop() {
        cancelAnimationFrame(loop);
        area.disconnect();
        el.remove();
      },
      /** Beschriftung aus cassetteInfo() und Bandstand p (0–1). */
      set(info, p = 0) {
        model.setInfo(info);
        model.setTape(p);
        render();
      },
      /** Neigt die Kassette: x und y von −1 bis 1, vom Zeiger aus gesehen (rechts und unten positiv). */
      tilt(x, y) {
        if (calm()) return;
        at.tx = clamp(x, -1, 1);
        at.ty = clamp(y, -1, 1);
        run();
      },
      /** Zurück in die gerade Ansicht; still stellt sie sofort gerade (vor einem Flug). */
      rest(still = false) {
        at.tx = 0; at.ty = 0;
        if (still) { at.x = 0; at.y = 0; at.vx = 0; at.vy = 0; render(); } else run();
      },
    };
    return show;
  }

  /** Zieht Flächen, Licht und Spiegelung dem Füllstand nach; die Umgebung entsteht erst, wenn sie gebraucht wird. */
  function relight() {
    const paper = showPaper(), real = showReal();
    for (const node of PAPERS) node.visible = paper;
    for (const node of LITS) node.visible = real;
    for (const lamp of LAMPS) lamp.visible = real;
    for (const run of RELIT) run();
    if (!real) return;
    for (const [gl, room] of rooms) {
      if (!envs.has(gl)) envs.set(gl, surroundings(gl));
      room.environment = envs.get(gl);
    }
  }

  /** Lässt den Füllstand in ms Millisekunden auf level laufen und zeichnet Bühne und Schaustück dabei mit. */
  let pouring = 0;
  function pour(level, ms) {
    cancelAnimationFrame(pouring);
    const from = FILL.value, t0 = performance.now();
    const paint = () => {
      relight();
      if (canvas.isConnected) draw();
      show?.redraw();
    };
    if (calm() || ms <= 0 || from === level) {
      FILL.value = level;
      FILL_SLOSH.value = 0;
      paint();
      return;
    }
    const step = (now) => {
      const t = clamp((now - t0) / ms, 0, 1);
      // Gleichmäßiger Zulauf mit weichem Anfang und Ende; der Spiegel schwappt beim Einlaufen und kommt zum Ende hin zur Ruhe.
      FILL.value = from + (level - from) * (0.55 * t + 0.45 * t * t * (3 - 2 * t));
      FILL_SLOSH.value = level > from ? Math.min(1, t * 7) * Math.pow(1 - t, 1.3) : 0.3 * Math.sin(Math.PI * t);
      FILL_T.value = (now - t0) / 1000;
      paint();
      if (t < 1) pouring = requestAnimationFrame(step);
    };
    pouring = requestAnimationFrame(step);
  }

  /**
   * Material-Ansicht an oder aus: Körper mit Farbe, Licht, Schatten, Spiegelung und fotografierten Werkstoffen statt Papier. Gilt für
   * Standbilder, Deck und Schaustück. Eingeschaltet wird erst, wenn die Bilder geladen sind und die Zeichnung einen Augenblick zu sehen
   * war; dann steigt das Material von unten hoch (POUR_MS). Das Versprechen meldet den Beginn.
   */
  let wanted = false;
  async function setMaterial(on) {
    wanted = Boolean(on);
    if (wanted) await Promise.all([loadTextures(), new Promise((done) => setTimeout(done, 600))]);
    if (wanted !== Boolean(on) || wanted === lit) return;
    lit = wanted;
    shots.clear();
    pour(lit ? 1 : 0, lit ? POUR_MS : 900);
  }

  /**
   * Baut alles ab (Wechsel auf die 2D-Ansicht): Abläufe anhalten, Grafikspeicher und WebGL-Kontexte freigeben. Das Modell ist danach
   * unbrauchbar; createTape3d() baut ein neues. Die Werkstoffe gelten für alle Modelle und legen sich beim nächsten wieder an.
   */
  function dispose() {
    wanted = false;                         // ein wartendes setMaterial() bricht ab
    cancelAnimationFrame(pouring);
    cancelAnimationFrame(raf);
    tweens.length = 0;
    stage.detach();
    sizes.disconnect();
    window.removeEventListener("resize", onWindow);
    show?.stop();
    show = null;
    shots.clear();
    for (const [, room] of rooms) {
      room.traverse((node) => {
        node.geometry?.dispose();
        node.shadow?.dispose?.();
        for (const material of [node.material ?? []].flat()) {
          for (const value of Object.values(material)) if (value?.isTexture) value.dispose();
          material.dispose();
        }
      });
    }
    for (const texture of envs.values()) texture.dispose();
    target.dispose();
    for (const [gl] of new Map(rooms)) {
      gl.dispose();
      gl.forceContextLoss();
    }
    for (const [list, length] of shared) list.length = length;
    lit = false;
    FILL.value = 0;
    FILL_SLOSH.value = 0;
  }

  return { snapshot, stage, showpiece, setMaterial, dispose, pourMs: POUR_MS };
}
