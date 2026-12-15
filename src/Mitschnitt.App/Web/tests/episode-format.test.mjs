import { test } from "node:test";
import assert from "node:assert/strict";
import {
  episodeBadges, hostLabel, missingChannelsText, topicMixLabel, nextRating, withTopicRating, safeHttpUrl, safeMediaUrl, scriptLines, topicBackground, topicBadges, topicCountLabel, topicFacts, topicLinks, topicQuestions,
  topicSources, topicSuggestion, withoutEpisode,
} from "../wwwroot/js/episode-format.js";

test("nur http(s)-Links sind erlaubt", () => {
  assert.equal(safeHttpUrl("https://example.com/a"), "https://example.com/a");
  assert.equal(safeHttpUrl(" http://example.com "), "http://example.com/");
  for (const value of ["javascript:alert(1)", "file:///C:/x", "data:text/html,x", "/relativ", "", null, 42]) {
    assert.equal(safeHttpUrl(value), null, String(value));
  }
});

test("Audio nur vom Medien-Host", () => {
  assert.equal(safeMediaUrl("https://media.mitschnitt.invalid/2026/1.mp3"), "https://media.mitschnitt.invalid/2026/1.mp3");
  assert.equal(safeMediaUrl("https://media.mitschnitt.invalid/"), null);
  assert.equal(safeMediaUrl("http://media.mitschnitt.invalid/1.mp3"), null);
  assert.equal(safeMediaUrl("https://evil.example/1.mp3"), null);
  assert.equal(safeMediaUrl(null), null);
});

test("Host ohne www", () => {
  assert.equal(hostLabel("https://www.github.com/x"), "github.com");
  assert.equal(hostLabel("kein link"), "");
});

test("Themenanzahl deutsch", () => {
  assert.equal(topicCountLabel(0), "Keine Themen");
  assert.equal(topicCountLabel(1), "1 Thema");
  assert.equal(topicCountLabel(4), "4 Themen");
  assert.equal(topicCountLabel(undefined), "Keine Themen");
});

test("Kennzeichen einer Folge: Flaute, Kurzfolge, Ersatzstimme, nur Text", () => {
  const labels = (e) => episodeBadges(e).map((b) => b.label);
  assert.deepEqual(labels({ kind: "NOTHING", isNothing: true }), ["Flaute"]);
  assert.deepEqual(labels({ kind: "SHORT", usesFallbackVoice: true, audioUrl: "https://media.mitschnitt.invalid/1.mp3" }), ["Kurzfolge", "Ersatzstimme"]);
  assert.deepEqual(labels({ kind: "FULL", audioUrl: null }), ["Nur Text"]);
  assert.deepEqual(labels({ kind: "FULL", audioUrl: "https://media.mitschnitt.invalid/1.mp3" }), []);
});

test("Kennzeichen eines Themas", () => {
  assert.deepEqual(topicBadges({ isMain: true, isShowcase: true, isUpdate: true, isTip: true }).map((b) => b.label),
    ["Hauptthema", "Showcase", "Update", "Tipp"]);
  assert.deepEqual(topicBadges({}), []);
});

test("Kanal und Art einer Meldung, ältere Folgen unverändert", () => {
  assert.deepEqual(topicBadges({ depth: "BRIEF", channelName: "Hof" }).map((b) => b.label), ["Kurzmeldung"]);
  assert.deepEqual(topicBadges({ depth: "DEEP", channelName: "Hof", isMain: true }).map((b) => b.label), ["Vertieft", "Hauptthema"]);
  assert.deepEqual(topicBadges({ depth: "DEEP", channelName: null }), []);
  assert.equal(topicMixLabel([{ depth: "DEEP" }, { depth: "BRIEF" }]), "2 Themen, 1 kurz");
  assert.equal(topicMixLabel([{}]), "1 Thema");
  assert.equal(missingChannelsText(["Hof", "Garten"]), "Diesmal ohne Platz: Hof, Garten");
  assert.equal(missingChannelsText(undefined), null);
});

test("Belege behalten Text, Quelle nur wenn gültig", () => {
  const facts = topicFacts({ facts: [{ text: "A", sourceUrl: "https://a.example" }, { text: "B", sourceUrl: "javascript:x" }, { text: " " }, null] });
  assert.deepEqual(facts, [{ text: "A", url: "https://a.example/" }, { text: "B", url: null }]);
  assert.deepEqual(topicFacts({ facts: "kaputt" }), []);
});

test("Ressourcenlinks mit Typ, Ersatzbeschriftung und ohne ungültige", () => {
  const links = topicLinks({ links: [
    { type: "REPO", url: "https://github.com/x/y", label: "Repo" },
    { type: "FOO", url: "https://www.example.com/d", label: "" },
    { type: "DOCS", url: "ftp://x" },
  ] });
  assert.deepEqual(links, [
    { url: "https://github.com/x/y", label: "Repo", typeLabel: "Repository", icon: "code" },
    { url: "https://www.example.com/d", label: "example.com", typeLabel: "Link", icon: "link" },
  ]);
});

test("Quellen ohne Dubletten, offene Fragen ohne Leeres", () => {
  assert.deepEqual(topicSources({ sourceUrls: ["https://a.example/1", "https://a.example/1", "nix"] }), [{ url: "https://a.example/1", label: "a.example" }]);
  assert.deepEqual(topicQuestions({ openQuestions: ["Wann?", "", 3] }), ["Wann?"]);
});

test("Hintergrund nur mit Frage, Antwort und gültigem Beleg; ältere Folgen ohne Feld", () => {
  assert.deepEqual(topicBackground({}), []);
  assert.deepEqual(topicBackground({ background: null }), []);
  assert.deepEqual(topicBackground({ background: [
    { question: "Wie?", answer: "So.", sourceUrl: "https://wiki.example/x" },
    { question: "Ohne Beleg", answer: "Nein" },
    { question: "Böse", answer: "x", sourceUrl: "javascript:alert(1)" },
    { question: "", answer: "Leer", sourceUrl: "https://wiki.example/y" },
  ] }), [{ question: "Wie?", answer: "So.", url: "https://wiki.example/x" }]);
});

test("Einsatzvorschlag nur mit Idee", () => {
  assert.deepEqual(topicSuggestion({ suggestion: { projectName: "Mitschnitt", area: "Pipeline", idea: "Cache", benefit: "" } }),
    { project: "Mitschnitt", area: "Pipeline", idea: "Cache", benefit: null });
  assert.equal(topicSuggestion({ suggestion: { projectName: "x" } }), null);
  assert.equal(topicSuggestion({}), null);
});

test("Skriptzeilen aus Dialog und Schlussblock", () => {
  const lines = scriptLines({ dialogue: [{ speaker: "A", text: "Hallo" }, { speaker: "X", text: "Du" }, { speaker: "B", text: "" }], closing: [{ text: "Links in der App" }] });
  assert.deepEqual(lines, [
    { section: "dialogue", speaker: "A", text: "Hallo" },
    { section: "dialogue", speaker: "A", text: "Du" },
    { section: "closing", speaker: null, text: "Links in der App" },
  ]);
  assert.deepEqual(scriptLines({}), []);
  assert.deepEqual(scriptLines(null), []);
});

test("Gelöschte Folge verschwindet aus der Liste", () => {
  assert.deepEqual(withoutEpisode({ items: [{ id: 1 }, { id: 2 }] }, 1), { items: [{ id: 2 }] });
  assert.equal(withoutEpisode(null, 1), null);
});

test("Derselbe Daumen nimmt die Bewertung zurück, der andere ersetzt sie", () => {
  assert.equal(nextRating(null, "UP"), "UP");
  assert.equal(nextRating("UP", "UP"), null);
  assert.equal(nextRating("UP", "DOWN"), "DOWN");
});

test("Bewertung wird nur am betroffenen Thema gesetzt", () => {
  const detail = { topics: [{ id: 1, rating: null }, { id: 2, rating: "UP" }] };
  assert.deepEqual(withTopicRating(detail, 1, "DOWN", "zu groß").topics,
    [{ id: 1, rating: "DOWN", ratingReason: "zu groß" }, { id: 2, rating: "UP" }]);
  assert.deepEqual(withTopicRating(detail, 2, null).topics, [{ id: 1, rating: null }, { id: 2, rating: null, ratingReason: null }]);
  assert.equal(withTopicRating(null, 1, "UP"), null);
});

test("Audio der Avalonia-Hülle nur unter /media/ des eigenen Ursprungs", () => {
  const own = "http://127.0.0.1:52123";
  assert.equal(safeMediaUrl("http://127.0.0.1:52123/media/2026/1.mp3", own), "http://127.0.0.1:52123/media/2026/1.mp3");
  assert.equal(safeMediaUrl("/media/2026/1.mp3", own), "http://127.0.0.1:52123/media/2026/1.mp3");
  assert.equal(safeMediaUrl("/media/", own), null);
  assert.equal(safeMediaUrl("/js/app.js", own), null);
  assert.equal(safeMediaUrl("http://127.0.0.1:9999/media/1.mp3", own), null);
  assert.equal(safeMediaUrl("https://example.com/media/1.mp3", own), null);
  assert.equal(safeMediaUrl("https://media.mitschnitt.invalid/2026/1.mp3", own), "https://media.mitschnitt.invalid/2026/1.mp3");
  assert.equal(safeMediaUrl("/media/1.mp3"), null);
});
