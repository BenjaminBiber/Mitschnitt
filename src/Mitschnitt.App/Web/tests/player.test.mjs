import { test } from "node:test";
import assert from "node:assert/strict";
import { createPlayerCache, nextRate, progressValue, rateLabel, RATES, seekTarget, timeLabel } from "../wwwroot/js/player.js";

test("Tempo läuft im Kreis", () => {
  assert.deepEqual(RATES.map(nextRate), [1.25, 1.5, 2, 0.75, 1]);
  assert.equal(nextRate(3), 1);
  assert.equal(rateLabel(1.25), "1,25×");
  assert.equal(rateLabel(1), "1×");
});

test("Springen bleibt innerhalb der Folge", () => {
  assert.equal(seekTarget(5, -10, 300), 0);
  assert.equal(seekTarget(100, 30, 300), 130);
  assert.equal(seekTarget(290, 30, 300), 300);
  assert.equal(seekTarget(NaN, 30, NaN), 30);
});

test("Zeitanzeige nutzt die gespeicherte Dauer, solange die Audio sie nicht kennt", () => {
  assert.equal(timeLabel(83, 372, 0), "1:23 / 6:12");
  assert.equal(timeLabel(0, NaN, 372), "0:00 / 6:12");
  assert.equal(timeLabel(0, NaN, null), "0:00 / –");
});

test("Fortschritt in Promille", () => {
  assert.equal(progressValue(0, 100), 0);
  assert.equal(progressValue(50, 100), 500);
  assert.equal(progressValue(150, 100), 1000);
  assert.equal(progressValue(10, NaN), 0);
});

test("Player-Cache liefert je Folge denselben Player und vergisst gelöschte", () => {
  const paused = [];
  const cache = createPlayerCache((episode) => ({ id: episode.id, querySelector: () => ({ pause: () => paused.push(episode.id) }) }));
  const a = cache.get({ id: 1, audioUrl: "https://media.mitschnitt.invalid/1.mp3" });
  assert.equal(cache.get({ id: 1, audioUrl: "https://media.mitschnitt.invalid/1.mp3" }), a);
  assert.notEqual(cache.get({ id: 1, audioUrl: "https://media.mitschnitt.invalid/1b.mp3" }), a);
  cache.get({ id: 12, audioUrl: null });
  cache.forget(1);
  assert.deepEqual(paused, [1, 1]);
  assert.equal(cache.size, 1);
});

test("Abspielen nutzt den Player der Folge, ohne Audio nichts", () => {
  const played = [];
  const cache = createPlayerCache((episode) => ({ querySelector: () => ({ play: () => { played.push(episode.id); return Promise.resolve(); } }) }));
  assert.equal(cache.play({ id: 3, audioUrl: "https://media.mitschnitt.invalid/3.mp3" }), true);
  assert.equal(cache.play({ id: 4, audioUrl: null }), false);
  assert.deepEqual(played, [3]);
  assert.equal(cache.size, 1);
});
