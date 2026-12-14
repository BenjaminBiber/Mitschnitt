// Kassette und Kassettenspieler als 3D-Modell: echte Körper, von denen nur die Kanten als Tintenlinien gezeichnet werden.
// Läuft nur im Browser mit WebGL 2 und wird von der Folgen-Ansicht nachgeladen; ohne WebGL bleibt die SVG-Kassette.
// Mit der Einstellung materialMode stehen dieselben Körper stattdessen beleuchtet da: Werkstoffe, Schatten, Spiegelung,
// gerundete Kanten, Etikett als Aufdruck (Material-Ansicht).
// Eine Bühne (ein Canvas) für das eingelegte Deck, dazu Standbilder der Kassetten für die Liste und ein Schaustück
// (eigenes Canvas) für die Übersicht, das sich dem Zeiger zuneigt.
import * as THREE from "./vendor/three.module.min.js";
import { GEO, tapePath } from "./cassette.js";
import { circleSegs, rectSegs, textSegs } from "./stroke-font.js";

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
  plastic: solid({ roughness: 0.5 }, { amount: [0.22, 0.16, 0.32, 0.08], tint: "#6b5a45", scale: [0.5, 0.5] }),      // Gehäuse des Spielers: Spuren dunkeln ab
  gloss: solid({ roughness: 0.24 }, { amount: [0.5, 0.3, 0.17, 0.04], tint: "#9a9a98", scale: [1, 1] }),             // Kassettenschale, Tasten, Spulenkern: Spuren hellen auf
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
const GLASS = pane(paneArt(512, 336, 60, 420), 0.2);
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
  const sun = new THREE.DirectionalLight(0xffffff, 1.55), sky = new THREE.HemisphereLight(0xffffff, 0x8a7f70, 0.12), eye = sun.shadow.camera;
  sun.position.set(x - 250, y + 420, z + 620);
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
const TONE = { shell: "#2b2927", label: "#efe6d2", metal: "#b4b1aa", tape: "#4a3324", hub: "#ebe7de", dark: "#3a3734", player: "#ece8dd", door: "#ddd6c6", spindle: "#e4e1d8", head: "#b9b6ae" };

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
function trap() {
  const s = new THREE.Shape();
  s.moveTo(X(110), Y(396)); s.lineTo(X(129), Y(317)); s.quadraticCurveTo(X(131), Y(310), X(138), Y(310)); s.lineTo(X(502), Y(310));
  s.quadraticCurveTo(X(509), Y(310), X(511), Y(317)); s.lineTo(X(530), Y(396)); s.lineTo(X(110), Y(396));
  return s;
}
const RINGS = 6, RING_N = 56, RING_STEP = 1.35;

/* Aufdruck des Etiketts in der Schrift der Oberfläche, an denselben Stellen wie die Strichschrift (Einheiten der Zeichnung). */
const LABEL_FONT = "700 20px Archivo";
function paintLabel(canvas, info) {
  const ctx = canvas.getContext("2d"), ink = "#1b1714";
  ctx.setTransform(canvas.width / 640, 0, 0, canvas.height / 400, 0, 0);
  ctx.fillStyle = TONE.label;
  ctx.fillRect(0, 0, 640, 400);
  const shade = ctx.createLinearGradient(36, 20, 604, 304);   // Licht von links oben: das Papier wird nach rechts unten etwas dunkler
  shade.addColorStop(0, "rgba(255,255,255,.3)"); shade.addColorStop(0.45, "rgba(255,255,255,0)"); shade.addColorStop(1, "rgba(80,52,24,.2)");
  ctx.fillStyle = shade;
  ctx.fillRect(0, 0, 640, 400);
  const paper = loaded("paperColor");
  if (paper) { // Papier aus dem Foto, über den Farbton gelegt
    ctx.globalCompositeOperation = "multiply";
    ctx.drawImage(paper, 0, 0, 640, 400);
    ctx.globalCompositeOperation = "source-over";
  }
  for (const [width, alpha] of [[16, 0.05], [7, 0.07], [2.5, 0.09]]) { // vergilbter Rand
    ctx.strokeStyle = "rgba(128,88,36," + alpha + ")";
    ctx.lineWidth = width;
    ctx.strokeRect(36, 20, 568, 284);
  }
  const say = (text, x, y, cap, align = "left", weight = 700) => { // cap: Höhe der Großbuchstaben
    ctx.font = weight + " " + cap / 0.69 + "px Archivo, sans-serif";
    if ("letterSpacing" in ctx) ctx.letterSpacing = cap * 0.07 + "px";
    ctx.textAlign = align;
    ctx.fillStyle = ink;
    ctx.fillText(String(text ?? ""), x, y);
  };
  say("A", 50, 70, 36, "left", 800);
  say("BAND NR.", 320, 42, 9, "center", 600);
  say(info.no, 320, 84, 28, "center", 800);
  say(info.date, 320, 276, 11, "center");
  say(info.length, 320, 294, 7.5, "center", 500);
  say("MITSCHNITT", 52, 294, 8.5, "left", 800);
  say(info.type, 540, 292, 13);
  ctx.strokeStyle = ink;                       // Schildchen mit Art der Folge
  ctx.lineWidth = 1.1;
  ctx.strokeRect(496, 34, 96, 22);
  ctx.fillStyle = ORANGE;
  ctx.fillRect(503, 40, 10, 10);
  say(info.category, 519, 49.5, 8);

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
    color: linear("#4a3222"), map, roughness: 0.4, metalness: 0.05, anisotropy: 0.75, anisotropyMap: aniso, envMapIntensity: 0.5,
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
  const g = k.build();
  // Beim schnellen Spulen verwischt der Lochkranz der Zeichnung zu Kreisen.
  g.userData.blur = fatLines([...circleSegs(0, 0, 41.6 * S, 4.05, 48), ...circleSegs(0, 0, 52.4 * S, 4.05, 48), ...circleSegs(0, 0, 47 * S, 4.05, 48)], lm.cut.mid);
  g.userData.blur.visible = false;
  g.add(g.userData.blur);
  return g;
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
  k.add(ext(holed(body(), [rr(new THREE.Path(), 11, 11, 618, 378, 14)]), 9.6), T(0, 0, -4.8), "fine");
  k.loop(outline, 6, "heavy").loop(outline, -6, "heavy").loop(outline, 0, "fine");
  k.tone(TONE.label, "matte").add(ext(holed(rr(new THREE.Shape(), 36, 20, 568, 284, 12), [win()]), 0.35), T(0, 0, 6)).tone(TONE.shell, "gloss");
  for (const z of [6, -7.3]) k.add(ext(holed(trap(), ports()), 1.3), T(0, 0, z), "mid", 28, extR(holed(trap(), z > 0 ? [...ports(), circ(320, 338, 8)] : ports()), 1.3, 0.5));
  k.tone(TONE.metal, "metal");
  for (const x of ROLLS) {
    k.add(cyl(16 * S, 0.5), T(X(x), Y(350), 6.25), "mid", 28, null).add(cyl(8.5 * S, 0.9), T(X(x), Y(350), 6.45), "mid", 28, null).add(cyl(16 * S, 7), T(X(x), Y(350), 0), "fine");
    k.real(cyl(15.5 * S, 1.4), T(X(x), Y(350), 4.7)).real(cyl(8.5 * S, 0.5), T(X(x), Y(350), 5.55));                 // Kappe der Rolle, unter der Oberfläche
    k.tone(ORANGE, "matte").real(new THREE.RingGeometry(11 * S, 13 * S, 32), T(X(x), Y(350), 5.42)).tone(TONE.metal, "metal");
  }
  for (const [x, y, z] of [...SCREWS.map(([sx, sy]) => [sx, sy, 6]), [320, 338, 7.3]]) {
    const r = 6 * S, cx = X(x), cy = Y(y), top = z - 0.55, tall = z > 6 ? 0.7 : 1;
    k.add(cyl(10 * S, 0.3, 20), T(cx, cy, z + 0.15), "fine", 28, null).outline([cx - r, cy, z + 0.32, cx + r, cy, z + 0.32, cx, cy - r, z + 0.32, cx, cy + r, z + 0.32]);
    k.real(cyl(1.15, tall, 20), T(cx, cy, top - tall / 2));                                                         // Schraubenkopf in der Senkung, mit Kreuzschlitz
    k.tone(TONE.dark, "matte").real(box(1.7, 0.28, 0.12), T(cx, cy, top + 0.04)).real(box(0.28, 1.7, 0.12), T(cx, cy, top + 0.04)).tone(TONE.metal, "metal");
  }
  k.tone(TONE.label, "matte").add(box(96 * S, 22 * S, 0.15), T(X(544), Y(45), 6.425), "fine", 28, null).tone(TONE.tape, "tape");   // Schildchen: in der Material-Ansicht aufgedruckt
  // Orange: Streifen auf dem Etikett, Ringe um die Umlenkrollen, Marken unter dem Fenster
  k.segs([X(48), Y(97), zt, X(592), Y(97), zt, X(48), Y(102), zt, X(592), Y(102), zt, X(40), Y(300), zt, X(600), Y(300), zt], "accent");
  for (const x of ROLLS) k.outline(circleSegs(X(x), Y(350), 12 * S, 6.52, 28), "accent");
  for (const x of [132, 508]) k.segs([X(x), Y(250), zt, X(x), Y(258), zt, X(x) - 1.2, Y(254), zt, X(x) + 1.2, Y(254), zt], "accent");
  for (const x of [-42, 42]) { // Löschschutz auf der Oberkante
    const y = Y(3) + 0.02;
    k.segs([x - 3.5, y, -2.5, x + 3.5, y, -2.5, x + 3.5, y, -2.5, x + 3.5, y, 2.5, x + 3.5, y, 2.5, x - 3.5, y, 2.5, x - 3.5, y, 2.5, x - 3.5, y, -2.5]);
  }
  k.add(box((568 - 72) * S, 0.14, 3.8), T(0, Y(366), 0), "fine").tone("#7a5a3c", "matte").add(box(34 * S, 8 * S, 3), T(0, Y(380), 0), "fine");   // Bandlauf unten, Andruckfilz
  const tag = flatOnly(new THREE.Mesh(new THREE.PlaneGeometry(10 * S, 10 * S), M.orange));
  tag.position.set(X(508), Y(45), 6.53);
  const pane = litOnly(new THREE.Mesh(new THREE.ShapeGeometry(rr(new THREE.Shape(), 132, 112, 376, 128, 14), 12), SHINE));   // Scheibe im Fenster, mit Lichtreflex
  for (let i = 0, at = pane.geometry.attributes.position, uv = pane.geometry.attributes.uv; i < at.count; i++) uv.setXY(i, (at.getX(i) / S + 320 - 132) / 376, (at.getY(i) / S + 200 - 160) / 128);
  pane.position.z = 5.4;
  // Etikett als Aufdruck (Material-Ansicht): ein Bild in den Maßen der Zeichnung, 2 Pixel je Einheit
  const art = document.createElement("canvas");
  art.width = 1280; art.height = 800;
  const print = new THREE.CanvasTexture(art), paper = new THREE.ShapeGeometry(holed(rr(new THREE.Shape(), 36, 20, 568, 284, 12), [win()]), 12);
  print.colorSpace = THREE.SRGBColorSpace;
  print.anisotropy = 4;
  const at = paper.attributes.position, uv = paper.attributes.uv;
  for (let i = 0; i < at.count; i++) uv.setXY(i, (at.getX(i) / S + 320) / 640, (at.getY(i) / S + 200) / 400);
  const face = litOnly(new THREE.Mesh(paper, encoded(new THREE.MeshStandardMaterial({ map: print, roughness: 0.92, metalness: 0, envMapIntensity: 0.62 }))));
  face.position.z = 6.36;
  face.receiveShadow = true;
  const shell = k.build(), wearAt = shell.userData.solid.geometry.attributes.uv, wearBase = wearAt.array.slice();
  group.add(shell, tag, pane, face);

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
  const reprint = () => { if (shown) { paintLabel(art, shown); print.needsUpdate = true; } };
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
        .text("A", X(50), Y(70), 36 * S, { w: "heavy", z: zt })
        .text("BAND NR.", X(320), Y(42), 9 * S, { align: "center", w: "fine", z: zt })
        .text(info.no, X(320), Y(84), 28 * S, { align: "center", w: "heavy", z: zt })
        .text(info.category, X(519), Y(49.5), 8 * S, { w: "fine", z: 6.52 })
        .text(info.date, X(320), Y(276), 11 * S, { align: "center", z: zt })
        .text(info.length, X(320), Y(294), 7.5 * S, { align: "center", w: "fine", z: zt })
        .text("MITSCHNITT", X(52), Y(294), 8.5 * S, { z: zt })
        .text(info.type, X(540), Y(292), 13 * S, { z: zt })
        .build();
      group.add(texts);
      relit();
      shown = info;
      const r = rng(seedOf(info.no)), ox = r(), oy = r();   // jedes Band trägt seine Spuren an anderer Stelle
      for (let i = 0; i < wearBase.length; i += 2) { wearAt.array[i] = wearBase[i] + ox; wearAt.array[i + 1] = wearBase[i + 1] + oy; }
      wearAt.needsUpdate = true;
      paintLabel(art, info);
      print.needsUpdate = true;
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
    setFast(on) {
      for (const side of ["L", "R"]) reels[side].hub.userData.blur.visible = on;
    },
  };
}

/* ───────── Spieler: klein und schlicht, kaum größer als die Kassette ───────── */

const PW = 130, PH = 96, PD = 30, CAV = 17, DOOR_Y = 10;      // Gehäuse, Schachttiefe, Drehpunkt der Klappe
const REST_Y = 35.25, REST_Z = -9, RISE = 72, OPEN = 0.37, HEAD0 = DOOR_Y - 3.5, HEAD_UP = 4, CY = DOOR_Y + REST_Y;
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
  k.segs([-52, 4.5, z, 22, 4.5, z], "accent").text("STEREO", 52, 3.3, 2.4, { align: "right", w: "fine", z });
  for (const x of [-58.5, 58.5]) k.segs(circleSegs(x, 91.3, 1.1, z, 14)).segs([x - 0.7, 90.6, z, x + 0.7, 92, z]);
  for (const x of [-32.4, -10.8, 10.8, 32.4]) k.segs([x, 88.6, z, x, 94, z]);                                            // Trennstriche zwischen den Zeichen
  k.segs(rectSegs(-24, 9.6, 24, 13, zb));                                                                  // Rückwand des Schachts
  for (const s of [-1, 1]) k.segs(circleSegs(s * 53, 81, 1.1, zb, 12)).segs(circleSegs(s * 53, 15, 1.1, zb, 12));
  k.tone(TONE.dark);
  for (const s of [-1, 1]) k.add(box(16, 1.2, 16), T(s * 40, -0.6, -15), "fine");                          // Füßchen
  k.add(box(3, 11, 6), T(-PW / 2 - 1.5, 72, -13), "mid");                                                  // Öse für die Trageschlaufe
  k.segs([-PW / 2 - 3.03, 68.5, -14.5, -PW / 2 - 3.03, 75.5, -14.5, -PW / 2 - 3.03, 68.5, -11.5, -PW / 2 - 3.03, 75.5, -11.5]);
  k.add(cyl(7, 5, 36), T(PW / 2 - 3.5, 58, -23.5), "mid");                                                 // Lautstärkerad in der Rückschale
  for (let i = -4; i <= 4; i++) {
    const a = (i * Math.PI) / 11, x = PW / 2 - 3.5 + 7.02 * Math.cos(a), y = 58 + 7.02 * Math.sin(a);
    k.segs([x, y, -25.9, x, y, -21.1]);
  }
  k.tone(TONE.metal, "metal").add(new THREE.CylinderGeometry(2.6, 2.6, 1.6, 20), T(52, PH + 0.8, -24), "fine");                      // Kopfhörerbuchse, hinter den Tasten
  for (const s of [-1, 1]) { // Führungsstifte, Tonwelle, Lager der Mitnehmer
    k.add(cyl(1, CAV - 2.5, 16), T(s * 13.1, CY + Y(362), -CAV / 2 - 1.25), "fine").add(cyl(0.7, CAV - 2, 12), T(s * 22.5, CY + Y(372), -CAV / 2 - 1), "fine")
      .add(cyl(4.2, 1, 28), T(s * X(GEO.R[0]), CY + Y(176), -CAV + 0.5), "fine");
  }
  group.add(k.build());

  const spindles = [-1, 1].map((s) => { // Mitnehmer mit drei Flügeln, drehen mit der Spule
    const kit = new Kit().tone(TONE.spindle).add(cyl(2.1, 7, 20), T(0, 0, 3.5), "fine");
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
  const opening = (w) => { // Fenster mit Ausschnitt für den Tonkopf
    w.moveTo(-45.5, 64); w.lineTo(45.5, 64); w.quadraticCurveTo(47.5, 64, 47.5, 62); w.lineTo(47.5, 7.5); w.lineTo(21, 7.5); w.lineTo(21, 1.4); w.lineTo(-21, 1.4);
    w.lineTo(-21, 7.5); w.lineTo(-47.5, 7.5); w.lineTo(-47.5, 62); w.quadraticCurveTo(-47.5, 64, -45.5, 64);
    return w;
  };
  frame.holes.push(opening(new THREE.Path()));
  dk.add(ext(frame, 1.5), T(0, 0, -1.5), "mid", 28, extR(holed(rrm(new THREE.Shape(), -58, 0.3, 58, 76.5, 3), [opening(new THREE.Path())]), 1.5, 0.35)).loop(rrm(new THREE.Shape(), -58, 0.3, 58, 76.5, 3).getPoints(8), 0, "heavy");
  for (const s of [-1, 1]) dk.add(box(35, 4, 13), T(s * 39.5, 2, REST_Z), "fine").add(box(3, 66, 13), T(s * 52.5, 33, REST_Z), "fine")
    .tone(TONE.metal, "metal").add(cylX(1.3, 12, 14), T(s * 42, 0.2, 0.5), "fine").tone(TONE.door);
  dk.add(box(26, 2.2, 1.4), T(34, 70.3, 0.7));                                                                        // Griffleiste
  for (let x = 23; x <= 45; x += 2.2) dk.segs([x, 69.4, 1.42, x, 71.2, 1.42]);
  dk.segs([-49.2, 6, 0.02, -22.6, 6, 0.02, 22.6, 6, 0.02, 49.2, 6, 0.02, -49.2, 6, 0.02, -49.2, 65.6, 0.02, 49.2, 6, 0.02, 49.2, 65.6, 0.02, -49.2, 65.6, 0.02, 49.2, 65.6, 0.02]);
  for (const s of [-1, 1]) dk.segs(circleSegs(s * 54.2, 3.8, 0.9, 0.02, 12));
  dk.text("MITSCHNITT", -52, 68.2, 3.6, { w: "mid", z: 0.02 });
  const door = dk.build(), pane = litOnly(new THREE.Mesh(new THREE.ShapeGeometry(opening(new THREE.Shape()), 6), GLASS));
  for (let i = 0, at = pane.geometry.attributes.position, uv = pane.geometry.attributes.uv; i < at.count; i++) uv.setXY(i, (at.getX(i) + 47.5) / 95, (at.getY(i) - 1.4) / 62.6);
  pane.position.z = -0.75;
  door.add(pane);
  door.position.set(0, DOOR_Y, 0);
  const ground = contactShadow(176, 78);
  ground.position.set(4, -1.22, -17);
  group.add(door, ground);

  // Fünf Tasten oben auf dem Gehäuse; ihr Zeichen steht darunter auf der Front. Jede hat eine unsichtbare Klickfläche über Taste und Zeichen.
  const keys = {}, hits = [];
  KEY_NAMES.forEach((name, i) => {
    const x = -43.2 + i * 21.6, y0 = PH + 2, kit = new Kit().tone(name === "play" ? ORANGE : TONE.dark, "gloss").add(box(18, 7, 10), null, "mid", 28, boxR(18, 7, 10, 0.9));
    for (const zz of [-2.5, 0, 2.5]) kit.segs([-6, 3.53, zz, 6, 3.53, zz]);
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
  return { group, door, head, spindles, keys, hits, setRate };
}

/* ───────── Bandsalat: Folge ohne Audio ───────── */

/* Das Band quillt oben aus dem Spalt der aufgesprungenen Klappe, wölbt sich dort zu ein paar Schlaufen (Krone), fällt vorn an
   der Klappe herunter und legt sich davor zu einem Haufen. Krone und Haufen sind feste Bahnen (je Folge anders); dazwischen
   hängt das fallende Stück von der Krone bis zur obersten, zuletzt gefallenen Stelle des Haufens. Alles in Millimetern des Spielers.
   Band biegt sich wie echtes Band nur um seine Breite: Schlaufen, Bögen und Knicke, dazu verdreht es sich langsam um sich selbst. */
const SPILL_W = 3.8, GROUND = -1.2, HANG_N = 48;
const HEAP = { x: 6, z: 46, rx: 62, rz: 33, h: 26, front: 9, length: 2600 };      // Haufen: Mitte, Ausdehnung, Höhe zuletzt, Abstand zur Front, Bandlänge
const CROWN = { x: 2, y: 88, z: 13, rx: 38, ry: 9, rz: 13, length: 520 };         // Krone im Spalt über der Kassette
/** Punkt (x, y, z im Raum der Klappe) bei der Öffnung ang, im Raum des Spielers. */
const onDoor = (x, y, z, ang, v = new THREE.Vector3()) => v.set(x, DOOR_Y + y * Math.cos(ang) - z * Math.sin(ang), y * Math.sin(ang) + z * Math.cos(ang));
const SLOT_Y = 63;                                                                 // hier wartet Band, das noch nicht heraus ist: knapp unter der Oberkante der Kassette
const SOURCE = new THREE.Vector3(-6, 64, -8), EDGE = { y: 84.5, z: 28 };          // wo das Band im Schacht endet, wo es über die Oberkante der Klappe geht
const QUELL = { well: 1300, fall: 560, lay: 3600 };                               // Dauer: quillt heraus, fällt vorn hinunter, legt den Haufen
/** Vorderseite der offenen Klappe in der Höhe y, mit Griffleiste und halber Bandbreite: Davor ist Platz für Band. */
const doorFront = (y) => 1.5 + Math.max(0, y - DOOR_Y) * Math.tan(OPEN) + 0.5 * SPILL_W;
const RIBBON = solid({ roughness: 0.38, metalness: 0.2, side: THREE.DoubleSide });   // dünnes Band: von beiden Seiten zu sehen
const PAPER_BOTH = paperOnly(new THREE.MeshBasicMaterial({ color: PAPER, side: THREE.DoubleSide, polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1 }));

/** Glatte Welle aus drei Sinus mit zufälliger Lage, Werte etwa von −1 bis 1. */
function wave(r) {
  const a = [r() * TAU, r() * TAU, r() * TAU], k = [0.11 + 0.12 * r(), 0.29 + 0.25 * r(), 0.05 + 0.06 * r()];
  return (x) => (Math.sin(x * k[0] + a[0]) + 0.6 * Math.sin(x * k[1] + a[1]) + 0.8 * Math.sin(x * k[2] + a[2])) / 2.4;
}
/**
 * Bahn eines Bands, je Millimeter ein Punkt mit Lage p und Querrichtung b (Breite). Es krümmt sich nur um b, mal eng, mal weit,
 * mal fast gerade, knickt ab und zu ab und verdreht sich langsam um die eigene Richtung. Es durchdringt sich nie selbst: Jeder
 * neue Punkt hält GAP Abstand zu allem Band davor (mehr als die Breite). Ist der Weg versperrt, biegt es aus; kommt es gar nicht
 * weiter, nimmt es die letzten Millimeter zurück und versucht es anders. So legt es sich auf das schon liegende Band statt hindurch.
 * steer(P, u, D, B) lenkt es in seinen Raum (Lenkung D für die Richtung), bound(Q, B, u) schiebt einen Punkt aus Boden und Wänden;
 * u läuft von 0 bis 1. Mit fallen liegt neues Band nur dort, wo darüber noch keins liegt: Es kommt von oben auf, wie fallendes Band.
 */
const GAP = 5, RECENT = 8, BENDS = [0.35, -0.35, 0.7, -0.7, 1.05, -1.05, 1.4, -1.4, 1.8, -1.8, 2.3, -2.3];
function ribbonWalk(r, P, T, B, length, steer, bound, fallen = false) {
  const curl = wave(r), twist = wave(r), n = Math.round(length) + 1, p = new Float32Array(n * 3), b = new Float32Array(n * 3), t = new Float32Array(n * 3);
  const side = new THREE.Vector3(), D = new THREE.Vector3(), next = new THREE.Vector3(), turned = new THREE.Vector3(), UP = new THREE.Vector3(0, 1, 0);
  const cells = new Map(), key = (Q) => `${Math.floor(Q.x / GAP)},${Math.floor(Q.y / GAP)},${Math.floor(Q.z / GAP)}`, keys = [];
  let roof = -Infinity;                                                         // oberste belegte Zellenreihe
  /** Frei, wenn kein Punkt vor upto näher als GAP liegt und, mit fallen, keiner darüber. */
  const free = (Q, upto) => {
    const cx = Math.floor(Q.x / GAP), cy = Math.floor(Q.y / GAP), cz = Math.floor(Q.z / GAP);
    for (let x = cx - 1; x <= cx + 1; x++) for (let y = cy - 1; y <= (fallen ? Math.max(cy + 1, roof) : cy + 1); y++) for (let z = cz - 1; z <= cz + 1; z++) {
      for (const j of cells.get(`${x},${y},${z}`) ?? []) {
        if (j >= upto) continue;
        const dx = p[j * 3] - Q.x, dy = p[j * 3 + 1] - Q.y, dz = p[j * 3 + 2] - Q.z;
        if (dx * dx + dy * dy + dz * dz < GAP * GAP || (fallen && dy > 0 && dx * dx + dz * dz < GAP * GAP)) return false;
      }
    }
    return true;
  };
  const step = (dir) => bound(next.copy(P).add(dir), B, i / (n - 1));
  /** Sucht eine freie Richtung nahe T: biegen wie Band (um die Breite), zur Seite, nach oben, zuletzt irgendwohin nach vorn. */
  const escape = (upto) => {
    side.crossVectors(T, B).normalize();
    for (const axis of [B, side]) for (const a of BENDS) if (free(step(turned.copy(T).applyAxisAngle(axis, a)), upto)) return T.copy(turned);
    for (const lift of [0.5, 1, 2, 4]) if (free(step(turned.copy(T).addScaledVector(UP, lift).normalize()), upto)) return T.copy(turned);
    for (let k = 0; k < 16; k++) {
      turned.set(r() - 0.5, r() - 0.5, r() - 0.5).multiplyScalar(2.4).add(T).normalize();
      if (free(step(turned), upto)) return T.copy(turned);
    }
    return null;
  };
  bound(P, B, 0);
  let i = 0, retries = 0;
  while (i < n) {
    p.set([P.x, P.y, P.z], i * 3);
    b.set([B.x, B.y, B.z], i * 3);
    t.set([T.x, T.y, T.z], i * 3);
    keys[i] = key(P);
    (cells.get(keys[i]) ?? cells.set(keys[i], []).get(keys[i])).push(i);
    roof = Math.max(roof, Math.floor(P.y / GAP));
    if (++i === n) break;
    const c = curl(i / 9);
    let turn = Math.sign(c) * (0.02 + 0.22 * Math.abs(c) ** 1.4);                // Krümmung je Millimeter: Radius etwa 4 bis 50 mm
    if (r() < 1 / 80) turn += (r() < 0.5 ? -1 : 1) * (0.8 + 0.9 * r());          // Knick
    side.crossVectors(B, T);
    T.multiplyScalar(Math.cos(turn)).addScaledVector(side, Math.sin(turn));
    const tw = 0.12 * twist(i / 7);
    side.crossVectors(T, B);
    B.multiplyScalar(Math.cos(tw)).addScaledVector(side, Math.sin(tw));
    steer(P, i / (n - 1), D.set(0, 0, 0), B);
    T.add(D).normalize();
    B.addScaledVector(T, -B.dot(T)).normalize();
    const upto = i - RECENT;
    if (!free(step(T), upto) && !escape(upto)) {
      // festgefahren: ein Stück zurück und mit einer anderen Biegung weiter
      const back = Math.min(i - 1, 6 + 3 * (retries++ % 12));
      for (let j = i - 1; j >= i - back; j--) cells.get(keys[j]).pop();
      i -= back;
      P.set(p[i * 3], p[i * 3 + 1], p[i * 3 + 2]);
      B.set(b[i * 3], b[i * 3 + 1], b[i * 3 + 2]);
      T.set(t[i * 3], t[i * 3 + 1], t[i * 3 + 2]).applyAxisAngle(B, (r() - 0.5) * 3).addScaledVector(UP, r() * 0.8).normalize();
      B.addScaledVector(T, -B.dot(T)).normalize();
      if (retries > 4000) throw new Error("Band findet keinen Platz");
      continue;
    }
    B.addScaledVector(T, -B.dot(T)).normalize();
    P.copy(step(T));
  }
  return { p, b, n };
}
/** Ergänzt eine Bahn um den höchsten Punkt bis zu jedem Punkt (top) und ein Raster ihrer Punkte für repel. */
function indexed(path) {
  const { p, n } = path, top = new Float32Array(n), cells = new Map();
  for (let j = 0; j < n; j++) {
    top[j] = Math.max(j ? top[j - 1] : -Infinity, p[j * 3 + 1]);
    const at = `${Math.floor(p[j * 3] / GAP)},${Math.floor(p[j * 3 + 1] / GAP)},${Math.floor(p[j * 3 + 2] / GAP)}`;
    (cells.get(at) ?? cells.set(at, []).get(at)).push(j);
  }
  return Object.assign(path, { top, cells });
}
/** Schiebt Q aus der Nähe (GAP) aller Punkte der Bahn mit Index in [from, upto). */
function repel(path, Q, from, upto) {
  const { p, cells } = path, cx = Math.floor(Q.x / GAP), cy = Math.floor(Q.y / GAP), cz = Math.floor(Q.z / GAP);
  for (let x = cx - 1; x <= cx + 1; x++) for (let y = cy - 1; y <= cy + 1; y++) for (let z = cz - 1; z <= cz + 1; z++) {
    for (const j of cells.get(`${x},${y},${z}`) ?? []) {
      if (j < from || j >= upto) continue;
      const dx = Q.x - p[j * 3], dy = Q.y - p[j * 3 + 1], dz = Q.z - p[j * 3 + 2], d = Math.hypot(dx, dy, dz);
      if (d >= GAP) continue;
      if (d < 1e-4) Q.y += GAP;
      else Q.set(p[j * 3] + (dx / d) * GAP, p[j * 3 + 1] + (dy / d) * GAP, p[j * 3 + 2] + (dz / d) * GAP);
    }
  }
}
/** Haufen vor dem Spieler, vom ersten Stück am Boden bis zum zuletzt gefallenen oben: Er füllt eine flache Kuppel, die mit ihm wächst. */
function heapPath(r) {
  const T = new THREE.Vector3(r() - 0.5, 0, r() - 0.5).normalize(), B = new THREE.Vector3(0, 1, 0).cross(T).normalize();
  if (r() < 0.5) B.set(0, 1, 0);
  return indexed(ribbonWalk(r, new THREE.Vector3(HEAP.x + 12 * (r() - 0.5), GROUND + 2, HEAP.z + 8 * (r() - 0.5)), T, B, HEAP.length, (P, u, D) => {
    const h = 5 + (HEAP.h - 5) * u ** 0.8, dx = (P.x - HEAP.x) / HEAP.rx, dz = (P.z - HEAP.z) / HEAP.rz, dy = Math.max(0, P.y - GROUND) / h;
    const q = Math.hypot(dx, dz, dy);
    if (q > 0.7) D.set(HEAP.x - P.x, GROUND + 0.3 * h - P.y, HEAP.z - P.z).normalize().multiplyScalar(Math.min(0.25, 0.22 * (q - 0.7)));
    D.y -= 0.03;                                                                  // es sackt nach unten, bis es aufliegt
    if (P.z < HEAP.front + 6) D.z += 0.08;                                        // nicht in den Spieler
  }, (Q, B) => {
    Q.y = Math.max(Q.y, GROUND + 0.12 + 0.5 * SPILL_W * Math.abs(B.y));
    Q.z = Math.max(Q.z, HEAP.front, doorFront(Q.y) + 2);                          // vor der schräg offenen Klappe
    return Q;
  }, true));
}
/**
 * Raum der Krone, stetig, damit kein Punkt springt: vorn liegt sie auf Kassette und Klappe, im Schacht bleibt sie unter dessen oberem
 * Rand und endet tief darin; vor der Oberkante der Klappe liegt nur ihr Anfang (u nahe 0), dort hängt das fallende Stück.
 */
function crownBound(Q, u) {
  Q.y = clamp(Q.y, Q.z > 1 ? 72 + Math.min(5, (Q.z - 1) * 2) : -Infinity, Q.z < 1 ? 85 : 85 + (Q.z - 1) * 4);
  Q.z = clamp(Q.z, -CAV + 2, Math.min(EDGE.z - 3 + 3 * Math.max(0, 1 - u / 0.03), u > 0.94 ? 1 - (u - 0.94) * 150 : Infinity));
  return Q;
}
/**
 * Krone: Das Band steigt hinter der Klappe aus dem Schacht, wölbt sich im Spalt über der Kassette zu Schlaufen und läuft über die
 * Oberkante der Klappe. Gebahnt wird sie rückwärts, von der Kante in den Schacht, damit sie genau an der Kante endet.
 */
function crownPath(r) {
  const T = new THREE.Vector3(0.3 * (r() - 0.5), 0.3, -1).normalize(), B = new THREE.Vector3(1, 0, 0), to = new THREE.Vector3();
  const start = new THREE.Vector3(CROWN.x + 24 * (r() - 0.5), EDGE.y, EDGE.z);
  const walk = ribbonWalk(r, start, T, B, CROWN.length, (P, u, D) => {
    const dx = (P.x - CROWN.x) / CROWN.rx, dy = (P.y - CROWN.y) / CROWN.ry, dz = (P.z - CROWN.z) / CROWN.rz, q = Math.hypot(dx, dy, dz);
    if (q > 0.8 && u > 0.04 && u < 0.8) D.set(CROWN.x - P.x, CROWN.y - P.y, CROWN.z - P.z).normalize().multiplyScalar(Math.min(0.3, 0.25 * (q - 0.8)));
    if (u > 0.75) D.add(to.copy(SOURCE).sub(P).normalize().multiplyScalar(1.5 * Math.min(1, (u - 0.75) / 0.15) ** 1.2));   // zum Schluss hinab in den Schacht
  }, (Q, B, u) => crownBound(Q, u));
  const { p, b, n } = walk;                                                     // umdrehen: aus dem Schacht zur Kante
  for (let i = 0, j = n - 1; i < j; i++, j--) for (const a of [p, b]) for (let d = 0; d < 3; d++) [a[i * 3 + d], a[j * 3 + d]] = [a[j * 3 + d], a[i * 3 + d]];
  return indexed(walk);
}
/**
 * Das fallende Stück als HANG_N Punkte in out, bis zum Anteil fall: von der Oberkante der Klappe vor ihr hinunter, über den Haufen
 * hinweg und von oben auf ihn bei Punkt k. Es hält Abstand zu Krone, Haufen und Klappe und bleibt dabei glatt.
 */
function hangPoints(crown, heap, k, fall, out) {
  const at = (path, i) => new THREE.Vector3(path.p[i * 3], path.p[i * 3 + 1], path.p[i * 3 + 2]);
  const edge = at(crown, crown.n - 1), land = at(heap, k), on = at(heap, Math.max(0, k - 1)).sub(land).normalize();   // on: weiter in den Haufen
  const lip = new THREE.Vector3(edge.x + 1, 78, doorFront(78) + 2.5), ay = heap.top[k] + 9;
  const apex = new THREE.Vector3(land.x, ay, Math.max(land.z, doorFront(ay) + 3));
  const sag = lip.clone().lerp(apex, 0.5).add(new THREE.Vector3(0, -1.5, 2.5));
  const curve = new THREE.CatmullRomCurve3([edge, edge.clone().add(new THREE.Vector3(0.5, 0.8, 2.6)), lip, sag, apex,
    land.clone().addScaledVector(on, -3).add(new THREE.Vector3(0, 4, 0)), land], false, "centripetal");
  for (let i = 0; i < HANG_N; i++) curve.getPointAt((fall * i) / (HANG_N - 1), out[i]);
  const last = fall >= 1 ? HANG_N - 1 : HANG_N, keep = [];
  for (let pass = 0; pass < 5; pass++) {
    for (let i = 1; i < last; i++) {
      const q = out[i];
      repel(crown, q, 0, crown.n - 8);
      repel(heap, q, 0, k - 10);
      if (q.y < EDGE.y - 2) q.z = Math.max(q.z, doorFront(q.y) + 0.5);
    }
    if (pass === 4) break;
    for (let i = 1; i < last; i++) keep[i] = (keep[i] ?? new THREE.Vector3()).copy(out[i]);   // glätten
    for (let i = 1; i < last; i++) if (i + 1 < HANG_N) out[i].copy(keep[i]).multiplyScalar(0.5).addScaledVector(keep[i - 1] ?? out[0], 0.25).addScaledVector(keep[i + 1] ?? out[i + 1], 0.25);
  }
  return out;
}

/**
 * Stoßweiser Vorschub, wie bei Band, das sich im Schacht staut, ausknickt und dann durchschlägt: n Schübe, jeder schnappt schnell
 * heraus, dazwischen zögert es und schiebt nur wenig nach. Mit fade werden die Schübe nach hinten kleiner und die Pausen länger.
 * at(ms) ist der Anteil (0–1) nach ms von total, rate(ms) die Geschwindigkeit, im Mittel 1.
 */
function surges(r, n, total, fade = 0) {
  const parts = [];
  let time = 0, amount = 0;
  for (let i = 0; i < n; i++) {
    const k = 1 - (fade * i) / n, size = (0.45 + r()) * k * (i === 0 ? 1.6 : 1), snap = 0.5 + 0.7 * r(), hold = (0.3 + 1.3 * r()) / k;
    parts.push({ t0: time, t1: time + snap, t2: time + snap + hold, a0: amount, a1: amount + size, a2: amount + size * 1.08 });
    time += snap + hold;
    amount += size * 1.08;
  }
  for (const q of parts) {
    for (const key of ["t0", "t1", "t2"]) q[key] *= total / time;
    for (const key of ["a0", "a1", "a2"]) q[key] /= amount;
  }
  const at = (ms) => {
    if (ms <= 0) return 0;
    const q = parts.find((x) => ms < x.t2);
    if (!q) return 1;
    if (ms < q.t1) return q.a0 + (q.a1 - q.a0) * (1 - (1 - (ms - q.t0) / (q.t1 - q.t0)) ** 3);   // schnappt heraus
    return q.a1 + ((q.a2 - q.a1) * (ms - q.t1)) / (q.t2 - q.t1);                                    // zögert und schiebt nach
  };
  return { at, rate: (ms) => ((at(ms + 10) - at(ms - 10)) / 20) * total };
}
/** Gedämpfte Feder nach einem Sprung von 0 auf 1, a ms danach: schießt um etwa e^(−π/(lag·freq)) über und schwingt aus. */
const springStep = (a, lag, freq) => (a <= 0 ? 0 : 1 - Math.exp(-a / lag) * (Math.cos(a * freq) + Math.sin(a * freq) / (lag * freq)));
/** Fallen über die Kante (x von 0 bis 1): Die Spitze schiebt sich zögernd über die Kante, kippt und fällt dann immer schneller. */
const dropAt = (x) => (x < 0.35 ? 0.08 * (x / 0.35) ** 2 * (3 - (2 * x) / 0.35) : 0.08 + 0.92 * Math.min(1, (x - 0.35) / 0.65) ** 2);

/**
 * Band des Bandsalats: Papierfläche mit Kanten für die Zeichnung, beleuchtetes Band für die Material-Ansicht, Schatten des Haufens.
 * door ist die Klappe des Spielers: Band, das noch nicht heraus ist, steckt in der Kassette darin und schwingt mit ihr.
 */
function makeSpill(door) {
  const max = HEAP.length + CROWN.length + 2 + HANG_N, pos = new Float32Array(max * 6), nor = new Float32Array(max * 6), index = [];
  for (let i = 0, a = 0; i < max - 1; i++, a += 2) index.push(a, a + 1, a + 3, a, a + 3, a + 2);
  const geo = new THREE.BufferGeometry();
  geo.setIndex(index);
  geo.setAttribute("position", new THREE.BufferAttribute(pos, 3).setUsage(THREE.DynamicDrawUsage));
  geo.setAttribute("normal", new THREE.BufferAttribute(nor, 3).setUsage(THREE.DynamicDrawUsage));
  tinted(geo, TONE.tape);
  const fill = flatOnly(new THREE.Mesh(geo, PAPER_BOTH)), body = litMesh(geo, RIBBON), edges = flatOnly(fatLines(new Float32Array(max * 12 + 6), LM.cut.fine));
  const lines = edges.geometry.attributes.iA.data.setUsage(THREE.DynamicDrawUsage), shade = contactShadow(HEAP.rx * 2.8, HEAP.rz * 2.8);
  fill.frustumCulled = body.frustumCulled = false;
  shade.position.set(HEAP.x, GROUND + 0.01, HEAP.z);
  const group = new THREE.Group();
  group.add(fill, body, edges, shade);
  group.visible = false;
  const P = new THREE.Vector3(), T = new THREE.Vector3(), B = new THREE.Vector3(), N = new THREE.Vector3(), Q = new THREE.Vector3();
  let m = 0;
  const put = (w = SPILL_W) => { // ein Punkt des Bands: Lage P, Richtung T, Breite B
    N.crossVectors(T, B).normalize();
    for (const [k, s] of [[m * 6, -0.5], [m * 6 + 3, 0.5]]) {
      pos[k] = P.x + B.x * w * s; pos[k + 1] = P.y + B.y * w * s; pos[k + 2] = P.z + B.z * w * s;
      nor[k] = N.x; nor[k + 1] = N.y; nor[k + 2] = N.z;
    }
    m++;
  };
  const point = (path, i, v) => v.set(path.p[i * 3], path.p[i * 3 + 1], path.p[i * 3 + 2]);
  const hang = Array.from({ length: HANG_N }, () => new THREE.Vector3());
  const width = (path, i, v) => v.set(path.b[i * 3], path.b[i * 3 + 1], path.b[i * 3 + 2]);

  const cp = new Float32Array(CROWN.length * 3 + 6), cs = new Float32Array(CROWN.length + 2), F = new THREE.Vector3(), S = new THREE.Vector3();

  return {
    group, heap: null, crown: null, well: 0, fall: 0, f: 0, ms: Infinity, shake: 0, feed: null, lay: null, emerge: null, waves: null,
    /** Neue Bahnen für Krone und Haufen und ein eigener Takt, in dem das Band herauskommt, je Folge anders. */
    shape(seed) {
      const r = rng(seed);
      this.crown = crownPath(r);
      this.heap = heapPath(r);
      this.feed = surges(r, 5 + Math.floor(r() * 2), QUELL.well);
      this.lay = surges(r, 11 + Math.floor(r() * 4), QUELL.lay, 0.55);
      this.waves = [wave(r), wave(r), wave(r)];
      // wann jedes Stück der Krone herauskommt: zuerst die Spitze, die bis zur Kante geschoben wird, zuletzt das Stück am Schacht
      const n = this.crown.n;
      this.emerge = new Float32Array(n);
      for (let j = 0, t = 0; j < n; j++) {
        while (t < QUELL.well && this.feed.at(t) < j / (n - 1)) t++;
        this.emerge[n - 1 - j] = t;
      }
    },
    /** Standbild. well: Krone heraus (0–1, sie wird von der Kassette her eingezogen); fall: Spitze vor der Klappe gefallen (0–1); f: Anteil des Haufens. */
    show(well, fall = 0, f = 0) {
      this.well = well;
      this.fall = fall;
      this.f = f;
      this.ms = Infinity;
      this.shake = 0;
      group.visible = Boolean(this.heap) && well > 0;
    },
    /**
     * Ablauf nach dem Aufplatzen, ms danach: Das Band quillt in Schüben heraus und federt nach, die Spitze kippt über die Kante und
     * fällt, dann wächst der Haufen im selben stoßweisen Takt. Gibt zurück, wie schnell gerade Band kommt (im Mittel 1).
     */
    play(ms) {
      const { well: W, fall: D } = QUELL, x = (ms - W) / D;
      this.ms = ms;
      this.well = this.feed.at(ms);
      this.fall = ms < W ? 0 : Math.max(0.001, dropAt(x));
      this.f = this.lay.at(ms - W - D);
      const pace = ms < W ? this.feed.rate(ms) : ms < W + D ? 0.5 : ms < W + D + QUELL.lay ? this.lay.rate(ms - W - D) : 0;
      this.shake = ms < W + D ? 0 : Math.min(3, pace);
      group.visible = Boolean(this.heap);
      return Math.min(3, pace);
    },
    /** Zeichnet das Band neu. */
    draw() {
      if (!group.visible) return;
      const { crown, heap } = this, k = Math.round(this.f * (heap.n - 1)), n = crown.n, live = Number.isFinite(this.ms);
      m = 0;
      // Krone: Was noch nicht heraus ist, steckt in der Kassette und wird nicht gezeichnet. Jedes Stück steigt, sobald es an der Reihe
      // ist, aus ihrer Oberkante in seine Lage, etwas seitlich versetzt, schießt darüber hinaus und sackt zurück; eine Welle läuft das
      // Band entlang und klingt ab. Benachbarte Stücke federn ähnlich, entfernte anders. Die Spitze kommt zuerst; der Rand des
      // Gezeichneten steckt noch in der Kassette, die mit der Klappe schwingt. Was zuletzt im Schacht liegt, erscheint gleich dort.
      const [lagOf, kickOf, sideOf] = this.waves ?? [];
      let from = 0;
      if (live) while (from < n - 1 && this.emerge[from] >= this.ms) from++;
      else from = clamp(Math.floor(n - 1 - this.well * (n + 40)) + 1, 0, n - 1);
      from = Math.max(0, from - 1);
      for (let i = from; i < n; i++) {
        point(crown, i, F);
        let g, a = 0;
        if (live) {
          a = this.ms - this.emerge[i];
          const lag = 80 + 35 * lagOf(i / 60);
          g = springStep(a, lag, (1.55 + 0.85 * kickOf(i / 45)) / lag);
        } else g = clamp((this.well * (n + 40) - (n - 1 - i)) / 40, 0, 1);
        const away = (1 - g) * clamp((F.z - 1) / 4, 0, 1);
        Q.copy(F).lerp(onDoor(0.6 * F.x, SLOT_Y, REST_Z, door.rotation.x, S), away);   // über 1 hinaus (away < 0): über die Lage hinaus
        if (live) {
          Q.x += 6 * sideOf(i / 50) * away;
          point(crown, Math.min(n - 1, i + 1), T).sub(point(crown, Math.max(0, i - 1), P)).normalize();
          N.crossVectors(T, width(crown, i, B)).normalize();
          const flap = 1.3 * clamp(g, 0, 1) * Math.exp(-Math.max(0, a) / 320) * Math.sin(Math.max(0, a) * 0.05 - i * 0.21)
            + 0.5 * this.shake * (i / n) ** 3 * Math.sin(this.ms * 0.27 + i * 0.4);                    // beim Nachziehen zittert es zur Kante hin
          Q.addScaledVector(N, flap);
        }
        crownBound(Q, (n - 1 - i) / (n - 1));
        cp.set([Q.x, Q.y, Q.z], i * 3);
        cs[i] = g;
      }
      for (let i = from; i < n; i++) {
        P.fromArray(cp, i * 3);
        T.fromArray(cp, Math.min(n - 1, i + 1) * 3).sub(Q.fromArray(cp, Math.max(from, i - 1) * 3)).normalize();
        width(crown, i, B).addScaledVector(T, -B.dot(T)).normalize();
        put(SPILL_W * clamp(0.3 + 1.4 * cs[i], 0.3, 1));                           // ganz eingezogen schmaler, damit es sich dort nicht staut
      }
      if (this.well >= 1 && this.fall > 0) { // fällt über die Oberkante der Klappe nach vorn und hinunter auf den Haufen
        hangPoints(crown, heap, k, this.fall, hang);
        const from = width(crown, crown.n - 1, new THREE.Vector3()), flat = new THREE.Vector3(1, 0, 0), to = width(heap, k, new THREE.Vector3());
        if (from.dot(flat) < 0) from.negate();                   // Breite dreht sich ohne Sprung: von der Krone flach zur Kamera, unten in die Lage am Haufen
        if (to.dot(flat) < 0) to.negate();
        const ease = (x) => { const c = clamp(x, 0, 1); return c * c * (3 - 2 * c); };
        for (let i = 1; i < HANG_N; i++) {
          const u = (this.fall * i) / (HANG_N - 1);
          P.copy(hang[i]);
          if (live) { // pendelt beim Fallen und nach dem Aufkommen aus, die freie Spitze am meisten
            const a = this.ms - QUELL.well;
            P.x += 2.6 * Math.sin(Math.PI * (i / (HANG_N - 1)) * (this.fall >= 1 ? 1 : 0.5)) * (1 - Math.exp(-a / 80)) * Math.exp(-a / 420) * Math.sin(a * 0.024 + 0.5);
          }
          T.copy(hang[Math.min(HANG_N - 1, i + 1)]).sub(hang[i - 1]).normalize();
          B.copy(from).lerp(flat, ease(u / 0.3)).lerp(to, ease((u - 0.75) / 0.25));
          B.addScaledVector(T, -B.dot(T)).normalize();
          put();
        }
        if (this.fall >= 1) {
          for (let i = k - 1; i >= 0; i--) {
            point(heap, i, P);
            point(heap, Math.max(0, i - 1), T).sub(point(heap, i + 1, Q)).normalize();
            width(heap, i, B);
            put();
          }
        }
      }
      geo.setDrawRange(0, 6 * (m - 1));
      geo.attributes.position.needsUpdate = geo.attributes.normal.needsUpdate = true;
      const seg = lines.array;
      let s = 0;
      for (let i = 0; i < m - 1; i++) { // beide Kanten des Bands, dazu das freie Ende
        for (const o of [0, 3]) { seg.set(pos.subarray(i * 6 + o, i * 6 + o + 3), s); seg.set(pos.subarray(i * 6 + 6 + o, i * 6 + 9 + o), s + 3); s += 6; }
      }
      seg.set(pos.subarray((m - 1) * 6, m * 6), s);
      s += 6;
      lines.needsUpdate = true;
      edges.geometry.instanceCount = s / 6;
      shade.scale.setScalar(this.fall >= 1 ? 0.3 + 0.7 * this.f : 0.001);
    },
  };
}

/* ───────── Bühne und Standbilder ───────── */

const SHOTS = {
  rest: { yaw: 0.14, pitch: 0.16, zoom: 1, x: 2, y: 50 },         // Spieler füllt das Bild
  insert: { yaw: 0.34, pitch: 0.34, zoom: 1.55, x: 0, y: 72 },    // schräg von oben, Platz über der offenen Klappe
  spill: { yaw: 0.22, pitch: 0.3, zoom: 1.4, x: 6, y: 38 },      // etwas von oben, mit dem Haufen vor dem Spieler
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
  const spill = makeSpill(player.door), ghostSpill = makeSpill(player.door);          // Bandsalat der eingelegten Kassette, und einer, der beim Auswerfen eingezogen wird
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
    tape.setTape(look.p);
    tape.setSpin(look.aL + look.offL, look.aR + look.offR);
    player.spindles[0].rotation.z = (-(look.aL + look.offL) * Math.PI) / 180;
    player.spindles[1].rotation.z = (-(look.aR + look.offR) * Math.PI) / 180;
    for (const key of Object.values(player.keys)) key.group.position.y = key.y0 - 2.4 * key.press;
    spill.draw();
    ghostSpill.draw();
    renderer.render(scene, camera);
  }
  const draw = () => { frame(); paint(); };

  /* Zeichnet, solange sich etwas bewegt: Kamera unterwegs, Taste im Hub, ein Ablauf aktiv. */
  function step(now) {
    raf = 0;
    const dt = Math.min(0.05, (now - last) / 1000);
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
    if (moving || tweens.length) wake();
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
  new ResizeObserver(resize).observe(canvas);
  window.addEventListener("resize", () => { if (floating) resize(); });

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

  /** Bandsalat ohne Bewegung: Klappe offen, Tonkopf unten, das Band liegt als Haufen vor dem Spieler. */
  function jammed() {
    player.door.rotation.x = OPEN;
    player.head.position.y = HEAD0;
    spill.show(1, 1, 1);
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
    spill.show(0, 0);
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
    spill.show(0, 0);
    wake();
  }

  /**
   * Bandsalat bei einer Folge ohne Audio, als kleine Slapstick-Nummer: Die Kassette läuft an, dann stimmt etwas nicht – die rechte
   * Spule stottert, die linke rast, der Spieler wackelt, bläht sich auf, die Tasten klappern, die Klappe zittert. Dann platzt er
   * auf: Die Klappe fliegt auf, das Gerät hüpft und federt nach, das Band schießt heraus, plustert sich zum Haufen und sackt zusammen.
   */
  async function tangle(alive) {
    const play = player.keys.play, keys = Object.values(player.keys), body = player.group, RUN = 250;
    /** Läuft ms lang und dreht die Spulen mit vL und vR Grad je Sekunde (gegen den Uhrzeigersinn, wie beim Abspielen). */
    const spin = (ms, vL, vR, more) => {
      let was = 0;
      return tween(ms, alive, (e, t) => {
        const dt = ((t - was) * ms) / 1000;
        was = t;
        look.offL -= vL(t) * dt;
        look.offR -= vR(t) * dt;
        more?.(e, t);
      });
    };
    const still = () => { body.position.set(0, 0, 0); body.rotation.z = 0; body.scale.set(1, 1, 1); for (const key of keys) key.target = 0; };
    play.target = 1;
    play.up.visible = false;
    play.down.visible = true;
    if (!await spin(1200, (t) => RUN * Math.min(1, t / 0.15), (t) => RUN * Math.min(1, t / 0.15))) return;
    // Irgendwas stimmt nicht: Alles wird immer unruhiger.
    shot = SHOTS.spill;
    const door0 = player.door.rotation.x, head0 = player.head.position.y, TROUBLE = 1900;
    const swollen = (k, ms) => { // bläht sich auf, die Klappe wird von innen aufgedrückt
      const swell = 1 + 0.085 * k + 0.015 * k * Math.sin(ms / 45);
      body.scale.set(swell, 1 + 0.05 * k, swell);
      player.door.rotation.x = door0 + 0.05 * k + 0.08 * k * Math.max(0, Math.sin(ms / 31));
    };
    if (!await spin(TROUBLE, (t) => RUN + 1100 * t * t, (t) => RUN * Math.max(0, 1 - t / 0.12) + 560 * Math.sin(t * 47) * Math.min(1, t * 3), (e, t) => {
      const k = t * t, ms = t * TROUBLE;
      body.rotation.z = 0.06 * k * Math.sin(ms / 38) + 0.025 * k * Math.sin(ms / 23);                       // wackelt
      body.position.y = 2.6 * k * Math.abs(Math.sin(ms / 70));                                              // hüpft auf der Stelle
      swollen(k, ms);
      player.head.position.y = head0 + 0.8 * k * Math.sin(ms / 17);
      keys.forEach((key, i) => { key.target = key === play && t < 0.35 ? 1 : 0.7 * k * Math.max(0, Math.sin(ms / (34 + 9 * i) + i * 1.7)); });   // Tasten klappern
    })) return;
    // Schrecksekunde: Alles steht still und zittert nur noch, dann knallt es.
    for (const key of keys) key.target = 0;
    if (!await spin(320, () => 0, () => 0, (e, t) => {
      const ms = TROUBLE + t * 320;
      body.rotation.z = 0.004 * Math.sin(ms / 4);
      body.position.y = 0.25 * Math.abs(Math.sin(ms / 5));
      swollen(1 + 0.25 * e, ms);
    })) return;
    // Platzt auf
    play.up.visible = true;
    play.down.visible = false;
    const POP = 900, rx = player.door.rotation.x, hy = player.head.position.y;
    let popping = true;
    tween(POP, alive, (e, t) => {
      const x = t * (POP / 1000);
      player.door.rotation.x = OPEN + (rx - OPEN) * Math.exp(-5 * x) * Math.cos(11 * x) + 0.95 * Math.exp(-5 * x) * Math.sin(11 * x);   // fliegt weit auf und federt zurück
      const sy = 1 + 0.13 * Math.exp(-4.5 * x) * Math.sin(16 * x + 0.4) - 0.04 * (1 - Math.min(1, x * 6));          // streckt sich, staucht sich, federt aus
      body.scale.set(1 + (1 - sy) * 0.6, sy, 1 + (1 - sy) * 0.6);
      body.position.y = 7 * Math.max(0, Math.sin(Math.PI * Math.min(1, x / 0.34)));                                  // ein Hüpfer
      body.rotation.z = -0.05 * Math.exp(-4 * x) * Math.sin(13 * x);
      player.head.position.y = hy + (HEAD0 - hy) * Math.min(1, x * 5);
    }).then(() => { popping = false; });
    if (!await spin(100, () => 1400, () => 0)) return;
    // Das Band quillt stoßweise oben heraus, kippt über die Kante, fällt und legt den Haufen. Die linke Spule dreht im selben Takt,
    // der Spieler ruckt bei jedem Schub.
    const ALL = QUELL.well + QUELL.fall + QUELL.lay;
    if (!await spin(ALL, (t) => 250 + 1100 * spill.play(t * ALL), () => 0, (e, t) => {
      const ms = t * ALL, pace = spill.play(ms);
      if (popping) return;
      body.rotation.z = 0.007 * pace * Math.sin(ms / 19);
      body.position.y = 0.45 * pace * Math.abs(Math.sin(ms / 29));
    })) return;
    still();
    jammed();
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
      spill.show(0, 0);
      if (mute) spill.shape(seedOf(label?.no));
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
      spill.show(0, 0);
      ghostSpill.show(0, 0);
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
      spill.show(0, 0);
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
        ghostSpill.show(0, 0);
        done?.();
        dock();
        wake();
      };
      pendingOut = entry;
      float();
      ghost.setInfo(info);
      ghost.setTape(look.p);
      ghost.setSpin(look.aL + look.offL, look.aR + look.offR);
      const door0 = player.door.rotation.x, well0 = spill.well, fall0 = spill.fall, f0 = spill.f;
      ghostSpill.heap = spill.heap;             // ein Bandsalat wird beim Abheben blitzschnell eingezogen
      ghostSpill.crown = spill.crown;
      ghostSpill.show(well0, fall0, f0);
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
        if (well0 > 0) ghostSpill.show(well0 * (1 - ease((t - 0.08) / 0.06)), fall0 * (1 - ease((t - 0.05) / 0.05)), f0 * (1 - ease(t / 0.07)));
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
        ghostSpill.show(0, 0);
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
      model.group.rotation.set(-at.y * SHOW_PITCH, at.x * SHOW_YAW, -at.x * at.y * 0.04);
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
    new ResizeObserver(render).observe(el);

    show = {
      canvas: el,
      redraw: render,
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

  return { snapshot, stage, showpiece, setMaterial, pourMs: POUR_MS };
}
