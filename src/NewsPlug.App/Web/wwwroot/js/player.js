// Player für Folgen: Audio nur von https://media.newsplug.invalid/, Abspielen/Pause, Springen, Tempo, per Tastatur bedienbar.
import { el, icon } from "./ui.js";
import { formatDuration } from "./format.js";
import { safeMediaUrl } from "./episode-format.js";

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

/**
 * Baut den Player zu einer Folge { id, title, audioUrl, durationSeconds }.
 * Ohne gültige Audio-URL kommt ein Hinweis statt des Players.
 */
export function createPlayer(episode) {
  const src = safeMediaUrl(episode?.audioUrl);
  if (!src) {
    return el("div", { class: "player player--empty muted" }, icon("volume_off"), " Zu dieser Folge gibt es keine Audio.");
  }

  const audio = el("audio", { preload: "metadata", src });
  const playButton = el("button", { class: "player__play", type: "button", "aria-label": "Abspielen" }, icon("play_arrow"));
  const back = el("button", { class: "player__skip", type: "button", "aria-label": `${SKIP_BACK} Sekunden zurück` }, icon("replay_10"));
  const forward = el("button", { class: "player__skip", type: "button", "aria-label": `${SKIP_FORWARD} Sekunden vor` }, icon("forward_30"));
  const range = el("input", {
    class: "player__range", type: "range", min: "0", max: "1000", value: "0", "aria-label": `Position in „${episode.title ?? "Folge"}“`,
  });
  const time = el("span", { class: "player__time" }, timeLabel(0, NaN, episode.durationSeconds));
  const rate = el("button", { class: "player__rate", type: "button", "aria-label": "Tempo ändern" }, rateLabel(1));
  const error = el("span", { class: "player__error", role: "alert" });

  const update = () => {
    const playing = !audio.paused && !audio.ended;
    playButton.replaceChildren(icon(playing ? "pause" : "play_arrow"));
    playButton.setAttribute("aria-label", playing ? "Pause" : "Abspielen");
    range.value = String(progressValue(audio.currentTime, audio.duration));
    time.textContent = timeLabel(audio.currentTime, audio.duration, episode.durationSeconds);
  };

  playButton.addEventListener("click", () => {
    if (audio.paused || audio.ended) {
      audio.play().catch(() => { error.textContent = "Die Audio konnte nicht abgespielt werden."; });
    } else {
      audio.pause();
    }
  });
  back.addEventListener("click", () => { audio.currentTime = seekTarget(audio.currentTime, -SKIP_BACK, audio.duration); });
  forward.addEventListener("click", () => { audio.currentTime = seekTarget(audio.currentTime, SKIP_FORWARD, audio.duration); });
  range.addEventListener("input", () => {
    if (Number.isFinite(audio.duration) && audio.duration > 0) {
      audio.currentTime = (Number(range.value) / 1000) * audio.duration;
    }
  });
  rate.addEventListener("click", () => {
    audio.playbackRate = nextRate(audio.playbackRate);
    rate.textContent = rateLabel(audio.playbackRate);
  });
  for (const type of ["play", "pause", "ended", "timeupdate", "loadedmetadata", "durationchange"]) {
    audio.addEventListener(type, update);
  }
  audio.addEventListener("error", () => { error.textContent = "Die Audiodatei fehlt oder ist beschädigt."; });

  return el("div", { class: "player", "data-episode": episode.id }, audio, playButton, back, forward, range, time, rate, error);
}

/**
 * Hält je Folge einen Player, damit ein laufender Player beim Neuzeichnen der Ansicht nicht neu startet.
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
