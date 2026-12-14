import { test } from "node:test";
import assert from "node:assert/strict";
import {
  BLOCK_KINDS, blockKindInfo, blockLabel, blockOptionsForUrls, sourceBlockable, validateBlock, withBlock, withoutBlock,
} from "../wwwroot/js/blocklist-format.js";

test("Arten aus data-model.md in fester Reihenfolge", () => {
  assert.deepEqual(BLOCK_KINDS.map((k) => k.kind), ["DOMAIN", "X_ACCOUNT", "SUBREDDIT", "GITHUB_OWNER"]);
  assert.equal(blockKindInfo("SUBREDDIT").label, "Subreddit");
  assert.equal(blockKindInfo("NEU").label, "NEU");
});

test("Anzeige je Art", () => {
  assert.equal(blockLabel({ kind: "DOMAIN", value: "beispiel.de" }), "beispiel.de");
  assert.equal(blockLabel({ kind: "X_ACCOUNT", value: "simonw" }), "@simonw");
  assert.equal(blockLabel({ kind: "SUBREDDIT", value: "localllama" }), "r/localllama");
  assert.equal(blockLabel({ kind: "GITHUB_OWNER", value: "octocat" }), "github.com/octocat");
  assert.equal(blockLabel(null), "");
});

test("Quelle sperren nur für Reddit, X-Account, Feed und Seitenbeobachtung, nicht wenn schon gesperrt", () => {
  for (const type of ["REDDIT", "X_ACCOUNT", "FEED", "PAGE_WATCH"]) assert.equal(sourceBlockable({ type }), true, type);
  for (const type of ["HN_STORIES", "HN_SHOW", "GITHUB_SEARCH", "YOUTUBE_CHANNEL", "X_SEARCH"]) assert.equal(sourceBlockable({ type }), false, type);
  assert.equal(sourceBlockable({ type: "REDDIT", blocked: true }), false);
});

test("Vorprüfung je Art", () => {
  assert.equal(validateBlock("DOMAIN", "beispiel.de"), null);
  assert.equal(validateBlock("DOMAIN", " https://WWW.Beispiel.de:8080/pfad "), null);
  assert.equal(validateBlock("DOMAIN", "bücher.de"), null);
  assert.match(validateBlock("DOMAIN", "de"), /Domain angeben/);
  assert.match(validateBlock("DOMAIN", "192.168.0.1"), /Domain angeben/);
  assert.match(validateBlock("DOMAIN", "ftp://beispiel.de"), /Domain angeben/);
  assert.equal(validateBlock("X_ACCOUNT", "@SimonW"), null);
  assert.equal(validateBlock("X_ACCOUNT", "https://x.com/simonw/status/1"), null);
  assert.match(validateBlock("X_ACCOUNT", "viel_zu_langer_name_fuer_x"), /X-Konto/);
  assert.equal(validateBlock("SUBREDDIT", "r/LocalLLaMA"), null);
  assert.match(validateBlock("SUBREDDIT", "ab"), /Subreddit/);
  assert.equal(validateBlock("GITHUB_OWNER", "https://github.com/octocat/hello"), null);
  assert.match(validateBlock("GITHUB_OWNER", "octo_cat"), /GitHub/);
  assert.match(validateBlock("DOMAIN", "  "), /Wert/);
  assert.match(validateBlock("KEYWORD", "ki"), /Art/);
});

test("Vorschläge aus Adressen: Konto vor Domain, ohne Dubletten und schon Gesperrtes", () => {
  const options = blockOptionsForUrls([
    "https://www.reddit.com/r/LocalLLaMA/comments/abc/",
    "https://x.com/SimonW/status/1",
    "https://x.com/search?q=a",
    "https://github.com/OctoCat/repo",
    "https://News.Beispiel.de/a",
    "https://beispiel.de/b",
    "https://www.bücher.de/neu",
    "kein link",
    null,
  ], [{ kind: "DOMAIN", value: "beispiel.de" }]);

  assert.deepEqual(options.map((o) => `${o.kind}:${o.value}`), [
    "SUBREDDIT:localllama", "DOMAIN:reddit.com",
    "X_ACCOUNT:simonw", "DOMAIN:x.com",
    "GITHUB_OWNER:octocat", "DOMAIN:github.com",
    "DOMAIN:news.beispiel.de",
    "DOMAIN:xn--bcher-kva.de",
  ]);
  assert.equal(options[0].label, "r/localllama");
  assert.deepEqual(blockOptionsForUrls(undefined), []);
});

test("Liste nach Hinzufügen sortiert, nach Aufheben ohne Eintrag", () => {
  let data = { items: [{ id: 2, kind: "SUBREDDIT", value: "b" }] };
  data = withBlock(data, { id: 3, kind: "DOMAIN", value: "z.de" });
  data = withBlock(data, { id: 4, kind: "DOMAIN", value: "a.de" });
  assert.deepEqual(data.items.map((b) => b.id), [4, 3, 2]);
  assert.deepEqual(withoutBlock(data, 3).items.map((b) => b.id), [4, 2]);
  assert.deepEqual(withBlock(null, { id: 1, kind: "DOMAIN", value: "x.de" }).items.map((b) => b.id), [1]);
});
