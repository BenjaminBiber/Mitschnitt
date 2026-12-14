// Deck für Folgen: Audio nur von der Medienadresse der Hülle (safeMediaUrl), Abspielen/Pause, Spulen, Bandlineal, Tempo, per Tastatur bedienbar.
import { el, icon, sprite, svg } from "./ui.js";
import { formatDuration } from "./format.js";
import { safeMediaUrl } from "./episode-format.js";
import { buildRoute } from "./router.js";
import { GEO, buildCassette, cassetteInfo, formatClock, packRadius, setSpin, setTape } from "./cassette.js";

export const RATES = [1, 1.25, 1.5, 2, 0.75];
export const SKIP_BACK = 10;
export const SKIP_FORWARD = 30;

/** Nächstes Tempo im Kreis; Unbekanntes beginnt bei 1. */
export function nextRate(rate) {
  const index = RATES.indexOf(rate);
  return RATES[(index + 1) % RATES.length] ?? 1;
}

/** "1×", "1,25×" */
export function rateLabel(rate) {
  return `${String(rate).replace(".", ",")}×`;
}

/** Neue Position nach Springen um delta Sekunden, begrenzt auf 0..duration. */
export function seekTarget(current, delta, duration) {
  const now = Number.isFinite(current) ? current : 0;
  const end = Number.isFinite(duration) && duration > 0 ? duration : Infinity;
  return Math.min(Math.max(0, now + delta), end);
}

/** "1:23 / 6:12"; unbekannte Gesamtdauer nimmt fallbackSeconds. */
export function timeLabel(current, duration, fallbackSeconds) {
  const total = Number.isFinite(duration) && duration > 0 ? duration : fallbackSeconds;
  return `${formatDuration(Number.isFinite(current) ? current : 0)} / ${formatDuration(total)}`;
}

/** Fortschritt 0..1000 für den Schieberegler. */
export function progressValue(current, duration) {
  if (!Number.isFinite(current) || !Number.isFinite(duration) || duration <= 0) return 0;
  return Math.round(Math.min(1, Math.max(0, current / duration)) * 1000);
}

const TURN = 1 / 9; // eine volle Spulenumdrehung von Hand = ein Neuntel der Bandlänge
const SPOOL_SECONDS = 4.5; // so lange braucht eine gehaltene Spultaste für das ganze Band

/**
 * Baut das Deck zu einer Folge { id, title, audioUrl, durationSeconds, createdAt, kind, isNothing }: Die Kassette ist der
 * Abspielknopf, ihre Spulen lassen sich zum Spulen drehen; darunter Tasten, Bandlineal, Zeit und Tempo.
 * Ohne gültige Audio-URL steht die Kassette still und ein Hinweis ersetzt die Bedienung.
 */
export function createPlayer(episode) {
  const src = safeMediaUrl(episode?.audioUrl);
  const cassette = buildCassette(cassetteInfo(episode));
  const crops = ["tl", "tr", "bl", "br"].map((corner) => el("i", { class: `crop ${corner}` }));
  if (!src) {
    return el("section", { class: "deck deck--empty", "data-episode": episode?.id, "aria-label": "Kassettendeck" },
      el("div", { class: "well" }, crops, el("span", { class: "tape deck-tape" }, el("span", { class: "tape-shadow" }), cassette)),
      el("p", { class: "deck__note" }, icon("volume_off"), " Zu dieser Folge gibt es keine Audio."));
  }

  const audio = el("audio", { preload: "metadata", src });
  const tape = el("button", { class: "tape deck-tape", type: "button", "aria-label": "Folge abspielen" }, el("span", { class: "tape-shadow" }), cassette);
  const tagIcon = svg("use", { href: "#i-play" });
  const tagText = el("span", {}, "Abspielen");
  const tag = el("span", { class: "tape-tag", "aria-hidden": "true" }, svg("svg", {}, tagIcon), tagText);
  const well = el("div", { class: "well" }, crops, tape, tag);

  const key = (name, label, ...children) => el("button", { class: "key", type: "button", "data-key": name, "aria-label": label, title: label }, ...children);
  const rewind = key("rew", "Zurückspulen, gedrückt halten", sprite("i-rew", null));
  const playKey = key("play", "Abspielen", sprite("i-play", "ic-play"), sprite("i-pause", "ic-pause"));
  const forward = key("ff", "Vorspulen, gedrückt halten", sprite("i-ff", null));
  const rate = el("button", { class: "key key-rate", type: "button", "data-key": "rate", "aria-label": "Tempo ändern", title: "Tempo ändern" }, rateLabel(1));
  const eject = el("a", { class: "key", href: buildRoute("episodes"), "data-key": "eject", "aria-label": "Folge auswerfen", title: "Folge auswerfen" }, sprite("i-eject", null));

  const ghostText = el("span", {}, "00:00");
  const ghost = el("div", { class: "ruler-ghost" }, ghostText);
  const track = el("div", { class: "ruler-track" }, el("div", { class: "ruler-fill" }), ghost, el("div", { class: "ruler-head" }));
  const scale = el("div", { class: "ruler-scale" });
  const ruler = el("div", {
    class: "ruler", role: "slider", tabindex: "0", "aria-label": `Position in „${episode.title ?? "Folge"}“`,
    "aria-valuemin": "0", "aria-valuemax": "100", "aria-valuenow": "0",
  }, track, scale);
  const time = el("span", { class: "deck-time" }, timeLabel(0, NaN, episode.durationSeconds));
  const error = el("span", { class: "player__error", role: "alert" });
  const node = el("section", { class: "deck", "data-episode": episode.id, "aria-label": "Kassettendeck" },
    audio, well, el("div", { class: "controls" }, el("div", { class: "keys" }, rewind, playKey, forward, rate, eject), ruler, time, error));

  // Solange gespult oder gedreht wird, führt pos; sonst folgt pos der Audio.
  const state = { pos: 0, spool: null, hold: 0, scrub: false, resume: false, aL: 0, aR: 0, raf: 0, last: 0, scaleFor: -1, press: null, focus: null };
  const duration = () => (Number.isFinite(audio.duration) && audio.duration > 0 ? audio.duration
    : Number.isFinite(episode.durationSeconds) && episode.durationSeconds > 0 ? episode.durationSeconds : 0);
  const playing = () => audio.paused === false && !audio.ended;
  const moving = () => state.hold !== 0 || state.spool !== null || state.scrub;
  const calm = () => typeof matchMedia === "function" && matchMedia("(prefers-reduced-motion: reduce)").matches;
  const start = () => audio.play()?.catch?.(() => { error.textContent = "Die Audio konnte nicht abgespielt werden."; });

  function paint() {
    const total = duration();
    const p = total > 0 ? Math.min(1, Math.max(0, state.pos / total)) : 0;
    setTape(cassette, p);
    setSpin(cassette, state.aL, state.aR);
    node.deck?.onPaint?.(p, state.aL, state.aR, {
      playing: playing() || (state.resume && moving()), hold: state.hold, fast: state.hold !== 0 || state.spool !== null,
      press: state.press, focus: state.focus, rate: rate.textContent,
    });
    ruler.style?.setProperty("--p", p.toFixed(5));
    ruler.setAttribute("aria-valuenow", String(Math.round(p * 100)));
    ruler.setAttribute("aria-valuetext", `${formatClock(state.pos)} von ${formatClock(total)}`);
    time.textContent = timeLabel(state.pos, audio.duration, episode.durationSeconds);
    if (total !== state.scaleFor) {
      state.scaleFor = total;
      scale.replaceChildren(...[0, 0.25, 0.5, 0.75, 1].map((f) => el("span", {}, formatClock(total * f))));
    }
  }

  function sync() {
    const on = playing() || (state.resume && moving());
    node.classList.toggle("is-playing", on);
    node.classList.toggle("is-spooling", moving());
    playKey.classList.toggle("is-down", on);
    playKey.setAttribute("aria-label", on ? "Pause" : "Abspielen");
    tape.setAttribute("aria-label", on ? "Folge pausieren" : "Folge abspielen");
    tagText.textContent = on ? "Pausieren" : "Abspielen";
    tagIcon.setAttribute("href", on ? "#i-pause" : "#i-play");
    if (!moving()) state.pos = Number.isFinite(audio.currentTime) ? audio.currentTime : 0;
    paint();
    if (playing() || moving()) run();
  }

  /** Die Hand oder das Spulwerk übernimmt: Die Audio hält an und läuft danach an der neuen Stelle weiter. */
  function takeOver() {
    if (moving()) return;
    state.pos = Number.isFinite(audio.currentTime) ? audio.currentTime : 0;
    if (playing()) {
      state.resume = true;
      audio.pause();
    }
  }

  function release() {
    if (moving()) return;
    const total = duration();
    audio.currentTime = state.pos;
    const again = state.resume && (total <= 0 || state.pos < total - 0.05);
    state.resume = false;
    if (again) start();
    sync();
  }

  function tick(now) {
    state.raf = 0;
    const dt = Math.min(0.2, (now - state.last) / 1000);
    state.last = now;
    const total = duration();
    let v = 0;
    if (state.scrub) {
      v = 0; // die Hand hält die Spule
    } else if (state.hold) {
      v = (state.hold * total) / SPOOL_SECONDS;
    } else if (state.spool !== null) {
      const d = state.spool - state.pos, speed = Math.max(total / 1.5, Math.abs(d) * 4);
      if (Math.abs(d) <= speed * dt) {
        state.pos = state.spool;
        state.spool = null;
        release();
      } else {
        v = Math.sign(d) * speed;
      }
    } else if (playing()) {
      v = audio.playbackRate || 1;
      state.pos = audio.currentTime;
    }
    if (v && total > 0) {
      if (moving()) {
        state.pos = Math.min(total, Math.max(0, state.pos + v * dt));
        if ((state.pos >= total && v > 0) || (state.pos <= 0 && v < 0)) {
          state.hold = 0;
          state.spool = null;
          release();
        }
      }
      // Schnelles Spulen dreht sichtbar, aber nicht so schnell, dass die Spulen flimmern.
      const shown = Math.abs(v) <= 2 ? v : Math.sign(v) * 3.6, p = state.pos / total, k = (264 * 180) / Math.PI;
      state.aL -= ((shown * k) / packRadius(1 - p)) * dt;
      state.aR -= ((shown * k) / packRadius(p)) * dt;
    }
    if (node.isConnected) paint();
    if (playing() || moving()) run();
  }

  function run() {
    if (state.raf || typeof requestAnimationFrame !== "function") return;
    state.last = performance.now();
    state.raf = requestAnimationFrame(tick);
  }

  /** Spult zur Stelle t (Sekunden); bei reduzierter Bewegung springt die Audio direkt. */
  function seek(t) {
    const total = duration();
    const target = seekTarget(t, 0, total);
    if (calm() || total <= 0 || typeof requestAnimationFrame !== "function") {
      state.hold = 0;
      state.spool = null;
      audio.currentTime = target;
      sync();
      return;
    }
    takeOver();
    state.hold = 0;
    state.spool = target;
    sync();
  }

  function toggle() {
    error.textContent = "";
    if (moving()) { // mitten im Spulen: anhalten bzw. danach weiterspielen
      const on = state.resume;
      state.hold = 0;
      state.spool = null;
      state.scrub = false;
      state.resume = !on;
      release();
      return;
    }
    if (playing()) {
      audio.pause();
      return;
    }
    const total = duration();
    if (total > 0 && (audio.ended || audio.currentTime >= total - 0.05)) { // am Bandende erst zurückspulen
      if (calm()) {
        audio.currentTime = 0;
        start();
        return;
      }
      state.pos = total;
      state.resume = true;
      state.spool = 0;
      sync();
      return;
    }
    start();
  }

  // Kassette: Ein kurzer Klick spielt ab. Eine Spule greifen und im Kreis ziehen spult:
  // gegen den Uhrzeigersinn läuft das Band vor, im Uhrzeigersinn zurück.
  let grab = null, dragged = false;
  const point = (event) => {
    const mapped = node.deck.pointer?.(event); // die 3D-Bühne rechnet den Zeiger selbst auf die Kassette um
    if (mapped) return mapped;
    const r = cassette.getBoundingClientRect();
    return [((event.clientX - r.left) / r.width) * 640, ((event.clientY - r.top) / r.height) * 400];
  };
  const reelAt = (event) => {
    const total = duration();
    if (total <= 0) return null;
    const [x, y] = point(event), p = state.pos / total;
    for (const side of ["L", "R"]) {
      const [cx, cy] = GEO[side];
      if (Math.hypot(x - cx, y - cy) <= packRadius(side === "L" ? 1 - p : p) + 4) return { side, a: Math.atan2(y - cy, x - cx) };
    }
    return null;
  };
  const hover = (side) => { if ((well.dataset.on ?? "") !== side) well.dataset.on = side; };
  tape.addEventListener("pointerdown", (event) => {
    dragged = false;
    if (event.button !== 0) return;
    const key3d = node.deck.keyAt?.(event) ?? null;
    if (key3d) { // Taste am 3D-Spieler: Spultasten wirken, solange sie gehalten werden, die anderen beim Loslassen
      dragged = true; // der Klick danach gilt der Taste, nicht der Kassette
      state.press = key3d;
      try { tape.setPointerCapture?.(event.pointerId); } catch { /* Zeiger schon weg */ }
      if (spool[key3d]) spool[key3d].down(); else paint();
      return;
    }
    const hit = reelAt(event);
    if (!hit) return;
    grab = { side: hit.side, a: hit.a, moved: 0, on: false, id: event.pointerId };
    tape.setPointerCapture?.(event.pointerId);
  });
  tape.addEventListener("pointermove", (event) => {
    if (state.press) return;
    if (!grab) {
      hover(node.deck.keyAt?.(event) ? "K" : reelAt(event)?.side ?? "");
      return;
    }
    const [x, y] = point(event), [cx, cy] = GEO[grab.side];
    if (Math.hypot(x - cx, y - cy) < 5) return; // zu nah an der Achse, Winkel unzuverlässig
    const a = Math.atan2(y - cy, x - cx);
    let d = a - grab.a;
    if (d > Math.PI) d -= 2 * Math.PI;
    if (d < -Math.PI) d += 2 * Math.PI;
    grab.a = a;
    grab.moved += Math.abs(d);
    if (!grab.on) {
      if (grab.moved < 0.07) return; // erst ab einer kleinen Drehung gilt es als Spulen
      grab.on = true;
      dragged = true;
      state.hold = 0;
      state.spool = null;
      takeOver();
      state.scrub = true;
      well.classList.add("is-scrubbing");
      sync();
    }
    const total = duration(), before = state.pos;
    state.pos = Math.min(total, Math.max(0, state.pos - (d / (2 * Math.PI)) * total * TURN));
    if (state.pos !== before) { // am Bandende bleibt die Spule stehen
      const p = state.pos / total, rL = packRadius(1 - p), rR = packRadius(p), deg = (d * 180) / Math.PI;
      if (grab.side === "L") {
        state.aL += deg;
        state.aR += (deg * rL) / rR;
      } else {
        state.aR += deg;
        state.aL += (deg * rR) / rL;
      }
    }
    paint();
  });
  const drop = (event) => {
    if (state.press) {
      const name = state.press, hit = event?.type === "pointerup" && node.deck.keyAt?.(event) === name;
      state.press = null;
      try { tape.releasePointerCapture?.(event.pointerId); } catch { /* schon gelöst */ }
      if (spool[name]) spool[name].up();
      else if (hit && name === "play") toggle();
      else if (hit && name === "rate") rate.click();
      else if (hit && name === "eject") eject.click();
      paint();
      return;
    }
    if (!grab) return;
    try { tape.releasePointerCapture?.(grab.id); } catch { /* schon gelöst */ }
    const was = grab.on;
    grab = null;
    if (was) {
      state.scrub = false;
      well.classList.remove("is-scrubbing");
      release();
    }
  };
  tape.addEventListener("pointerup", drop);
  tape.addEventListener("pointercancel", drop);
  tape.addEventListener("pointerleave", () => { if (!grab) hover(""); });
  tape.addEventListener("click", () => {
    if (dragged) {
      dragged = false;
      return;
    }
    toggle();
  });
  well.addEventListener("pointermove", (event) => {
    const r = well.getBoundingClientRect();
    tag.style.setProperty("--mx", `${event.clientX - r.left}px`);
    tag.style.setProperty("--my", `${event.clientY - r.top}px`);
  });

  playKey.addEventListener("click", toggle);
  const spool = {}; // Spultasten nach Name, damit auch die Tasten am 3D-Spieler sie halten können
  for (const [button, direction] of [[rewind, -1], [forward, 1]]) {
    const down = () => {
      state.spool = null;
      takeOver();
      state.hold = direction;
      button.classList.add("is-down");
      sync();
    };
    const up = () => {
      button.classList.remove("is-down");
      if (state.hold !== direction) return;
      state.hold = 0;
      release();
    };
    spool[direction < 0 ? "rew" : "ff"] = { down, up };
    button.addEventListener("pointerdown", down);
    button.addEventListener("pointerup", up);
    button.addEventListener("pointerleave", up);
    button.addEventListener("pointercancel", up);
    button.addEventListener("blur", up);
    button.addEventListener("keydown", (event) => { if ((event.key === " " || event.key === "Enter") && !event.repeat) down(); });
    button.addEventListener("keyup", (event) => { if (event.key === " " || event.key === "Enter") up(); });
  }
  rate.addEventListener("click", () => {
    audio.playbackRate = nextRate(audio.playbackRate);
    rate.textContent = rateLabel(audio.playbackRate);
    paint();
  });
  // Mit 3D-Bühne ist die Tastenreihe unsichtbar und nur noch für Tastatur und Vorleser da; der Fokus wird am Spieler angezeigt.
  for (const button of [rewind, playKey, forward, rate, eject]) {
    button.addEventListener("focus", () => { state.focus = button.getAttribute("data-key"); paint(); });
    button.addEventListener("blur", () => { state.focus = null; paint(); });
  }

  const rulerAt = (event) => {
    const r = track.getBoundingClientRect();
    return Math.min(1, Math.max(0, (event.clientX - r.left) / r.width));
  };
  const ghostMove = (event) => {
    const f = rulerAt(event);
    ghost.style.left = `${f * 100}%`;
    ghostText.textContent = formatClock(f * duration());
    ghost.classList.toggle("flip", f > 0.9);
  };
  track.addEventListener("pointermove", ghostMove);
  track.addEventListener("pointerenter", ghostMove);
  track.addEventListener("pointerdown", ghostMove);
  track.addEventListener("click", (event) => seek(rulerAt(event) * duration()));
  ruler.addEventListener("keydown", (event) => {
    const from = state.spool ?? state.pos;
    if (event.key === "ArrowRight") {
      seek(from + SKIP_FORWARD);
      event.preventDefault();
    }
    if (event.key === "ArrowLeft") {
      seek(from - SKIP_BACK);
      event.preventDefault();
    }
  });

  for (const type of ["play", "pause", "ended", "timeupdate", "loadedmetadata", "durationchange", "seeked"]) audio.addEventListener(type, sync);
  audio.addEventListener("error", () => { error.textContent = "Die Audiodatei fehlt oder ist beschädigt."; });

  /**
   * Für Ansichten: Abspielen umschalten, anhalten, Fortschritt 0..1 lesen.
   * Die 3D-Bühne hängt sich über onPaint (Bandstand, Spulenwinkel, Tasten), pointer (Zeiger → Kassette) und keyAt (Zeiger → Taste
   * des Spielers) ein; repaint zeichnet neu.
   */
  node.deck = {
    onPaint: null,
    pointer: null,
    keyAt: null,
    repaint: paint,
    toggle,
    pause() {
      state.hold = 0;
      state.spool = null;
      state.scrub = false;
      state.resume = false;
      audio.pause?.();
    },
    progress() {
      const total = duration();
      return total > 0 ? Math.min(1, Math.max(0, state.pos / total)) : 0;
    },
  };
  paint();
  return node;
}

/**
 * Hält je Folge ein Deck, damit eine laufende Folge beim Neuzeichnen der Ansicht nicht neu startet.
 * Vergessene Folgen werden mit forget() entfernt und angehalten.
 */
export function createPlayerCache(factory = createPlayer) {
  const players = new Map();
  return {
    get(episode) {
      const key = `${episode.id}|${episode.audioUrl ?? ""}`;
      if (!players.has(key)) players.set(key, factory(episode));
      return players.get(key);
    },
    /** Spielt die Folge ab, z. B. nach „Letzte Folge abspielen“ im Tray; ohne Audio passiert nichts. */
    play(episode) {
      if (!episode?.audioUrl) return false;
      const audio = this.get(episode).querySelector?.("audio");
      audio?.play()?.catch?.(() => {});
      return Boolean(audio);
    },
    forget(id) {
      for (const [key, player] of players) {
        if (key.startsWith(`${id}|`)) {
          player.querySelector?.("audio")?.pause();
          players.delete(key);
        }
      }
    },
    get size() {
      return players.size;
    },
  };
}
