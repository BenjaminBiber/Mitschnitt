// Folgen als Archiv: unter #/episodes stehen die Kassetten in Reihen; #/episodes/<id> legt eine Folge ins Deck und zeigt
// rechts den Beitrag mit Hook, Themen, Skript und Lauf-Hinweisen. Die Ansicht behält ihre Knoten, damit Kassettenflug,
// Scrollstand und eine laufende Folge ein Neuzeichnen überstehen.
import { el, icon, badge, sprite, externalLink, emptyState, loadingState, errorState } from "../ui.js";
import { buildRoute } from "../router.js";
import { formatDuration } from "../format.js";
import {
  episodeBadges, nextRating, safeHttpUrl, scriptLines, topicBadges, topicCountLabel, topicFacts, topicLinks, topicQuestions, topicSources, topicSuggestion,
} from "../episode-format.js";
import { barcodeBars, buildCassette, cassetteInfo, setTape } from "../cassette.js";
import { canAnimate, createMotion, rectOf } from "../archive-motion.js";

const episodeId = (route) => (route?.params?.length > 0 ? Number(route.params[0]) : null);
const instances = new WeakMap();

export const episodesView = {
  /** Die Ansicht füllt das Fenster selbst, ohne Titel und Rand. */
  bare: true,

  /** Zustandsteile, deren Änderung die Ansicht neu zeichnet. */
  keys: () => ["episodes", "episode"],

  enter(ctx, route) {
    const id = episodeId(route);
    if (id) {
      ctx.actions.loadEpisode(id);
      // Die Liste steht links neben dem Beitrag; sie wird nur geholt, wenn sie noch fehlt.
      if (!ctx.store?.get().episodes?.data) ctx.actions.loadEpisodes?.();
    } else {
      ctx.actions.loadEpisodes();
    }
  },

  /** Beim Verlassen des Bereichs liegt keine Folge mehr im Deck; eine laufende Folge spielt weiter. */
  leave(ctx) {
    const view = instances.get(ctx);
    if (view) reset(view);
  },

  render(state, ctx) {
    const view = instanceFor(ctx);
    const id = episodeId(state.route);
    syncList(view, state.episodes);
    syncPane(view, state.episode, id);
    view.motion?.applyView(view.mode);
    if (view.motion && view.stale) {
      view.stale = false;
      requestAnimationFrame(() => {
        view.motion.updateStrip();
        view.motion.measureDeck();
      });
    }
    return view.root;
  },
};

function instanceFor(ctx) {
  let view = instances.get(ctx);
  if (view) return view;
  const list = el("ol", { class: "list" });
  const foot = { doc: el("p", { class: "foot-doc" }), barcode: el("div", { class: "barcode", "aria-hidden": "true" }), note: el("p", { class: "foot-note" }) };
  foot.node = el("footer", { class: "foot" }, el("div", { class: "foot-id" }, el("p", { class: "eyebrow" }, "Bandende"), foot.doc, foot.barcode, foot.note));
  const index = el("div", { class: "index" });
  const thumb = el("i");
  const post = el("article", { class: "post" });
  const pane = el("aside", { class: "pane", "aria-label": "Eingelegte Folge", "aria-hidden": "true" });
  view = {
    ctx, list, foot, index, thumb, post, pane,
    root: el("div", { class: "archive" }, index, el("div", { class: "strip", "aria-hidden": "true" }, thumb), pane),
    rows: new Map(), items: null, listKey: null, heard: new Map(),
    mode: "index", openId: null, deck: null, detailKey: null, navKey: null, message: null, stale: true, motion: null,
  };
  if (canAnimate()) {
    view.motion = createMotion(view, () => view.deck);
    document.addEventListener("keydown", (event) => onKey(view, event));
  }
  instances.set(ctx, view);
  return view;
}

function onKey(view, event) {
  if (!view.root.isConnected || view.mode !== "split" || event.defaultPrevented) return;
  if (event.key === "Escape") {
    window.location.hash = buildRoute("episodes");
  } else if (event.key === " " && view.deck?.deck && !event.target.closest?.("button, a, input, textarea, select, summary, [role=slider]")) {
    event.preventDefault();
    view.deck.deck.toggle();
  }
}

const mark = (node, name, on) => node?.classList?.toggle(name, on);

/* ───────── Liste ───────── */

function syncList(view, loadable) {
  const items = loadable?.data?.items;
  if (!items) {
    if (view.items) return; // die bisherige Liste bleibt stehen, bis die neue da ist
    const key = `state:${loadable?.status ?? "idle"}`;
    if (view.listKey === key) return;
    view.listKey = key;
    view.index.replaceChildren(loadable?.status === "error"
      ? errorState(`Folgen nicht verfügbar: ${loadable.error.message}`, { label: "Erneut versuchen", run: view.ctx.actions.loadEpisodes })
      : loadingState("Lade Folgen …"));
    return;
  }
  if (items === view.items) return;
  view.items = items;
  const keys = items.map((item) => JSON.stringify([item.id, item.title, item.createdAt, item.durationSeconds, item.topicCount, item.kind,
    item.isNothing, item.usesFallbackVoice, item.audioUrl ?? null]));
  const key = keys.join("\n");
  if (key === view.listKey) return;
  view.listKey = key;
  view.stale = true;
  if (items.length === 0) {
    view.rows = new Map();
    view.index.replaceChildren(emptyState("Noch keine Folge – jetzt erzeugen", { label: "Folge jetzt erzeugen", run: view.ctx.actions.startRun }));
    return;
  }
  // Unveränderte Reihen behalten ihre Knoten, damit ihr Zustand (liegt im Deck) erhalten bleibt.
  const rows = new Map();
  items.forEach((item, i) => {
    const old = view.rows.get(item.id);
    rows.set(item.id, old?.key === keys[i] ? old : buildRow(item, keys[i], view.heard.get(item.id) ?? 0));
  });
  view.rows = rows;
  mark(rows.get(view.openId)?.link, "is-loaded", true);
  view.list.replaceChildren(...[...rows.values()].map((row) => row.node));
  const newest = cassetteInfo(items[0]);
  view.foot.doc.textContent = `MS.ARCHIV${newest.year ? `.${newest.year}` : ""}`;
  view.foot.note.textContent = `${items.length === 1 ? "1 Folge liegt" : `${items.length} Folgen liegen`} im Archiv. Ältere Bänder bleiben, bis du sie löschst.`;
  bars(view.foot.barcode, 2026, 46);
  view.index.replaceChildren(view.list, view.foot.node);
}

function buildRow(item, key, heard) {
  const info = cassetteInfo(item);
  const cassette = buildCassette(info);
  setTape(cassette, heard);
  const tape = el("span", { class: "tape" },
    el("span", { class: "slot" }, el("span", { class: "slot-label" }, el("i"), "Liegt im Deck")),
    el("span", { class: "tape-shadow" }),
    cassette);
  const link = el("a", { class: "row", href: buildRoute("episodes", item.id), "data-id": item.id, "aria-label": `Folge ${info.no} einlegen: ${item.title}` },
    el("span", { class: "row-meta" },
      el("span", { class: "row-num", "data-n": info.no }, info.no),
      el("span", { class: "row-title" }, el("span", {}, item.title)),
      el("span", { class: "row-date" }, [info.date, item.durationSeconds ? formatDuration(item.durationSeconds) : null, topicCountLabel(item.topicCount)]
        .filter(Boolean).join(" · ")),
      el("span", { class: "badges" }, episodeBadges(item).map(badge))),
    tape);
  return { key, node: el("li", { class: "row-wrap" }, link), link, tape, cassette };
}

function bars(node, seed, count) {
  node.replaceChildren(...barcodeBars(seed, count).map(([width, gap]) => {
    const bar = el("i");
    if (bar.style) {
      bar.style.width = `${width}px`;
      bar.style.marginRight = `${gap}px`;
    }
    return bar;
  }));
}

/* ───────── Deck und Beitrag ───────── */

function syncPane(view, loadable, id) {
  if (id === null) {
    if (view.openId !== null || view.message) closePane(view);
    return;
  }
  const detail = loadable?.data?.episode?.id === id ? loadable.data : null;
  if (detail) {
    if (view.openId !== id) openEpisode(view, detail);
    else refreshPost(view, detail);
    return;
  }
  if (loadable?.status === "error") {
    const retry = loadable.error.code === "NOT_FOUND" ? null : { label: "Erneut versuchen", run: () => view.ctx.actions.loadEpisode(id) };
    showMessage(view, id, "error", () => errorState(loadable.error.message, retry));
    return;
  }
  // Solange die Folge lädt, bleibt alles stehen: Die Kassette fliegt erst, wenn der Beitrag da ist.
  // Ohne Reihe (Sprung von außen) oder ohne Bewegung zeigt die Seite stattdessen den Ladezustand.
  if (view.openId === null && (!view.motion || !view.root.isConnected || !view.rows.has(id))) {
    showMessage(view, id, "loading", () => loadingState("Lade Folge …"));
  }
}

function setMode(view, mode, keep) {
  if (view.mode === mode) return null;
  view.mode = mode;
  return view.motion?.relayout(mode, keep ?? null, view.root.isConnected) ?? null;
}

/** Nimmt die eingelegte Folge aus dem Deck: Fortschritt merken, anhalten, Kassette zurück in ihr Fach. */
function eject(view, live) {
  const id = view.openId, deck = view.deck;
  if (id === null || !deck) return;
  const row = view.rows.get(id) ?? null;
  view.heard.set(id, deck.deck?.progress() ?? 0);
  deck.deck?.pause();
  if (row) setTape(row.cassette, view.heard.get(id));
  const cassette = live && row ? deck.querySelector("svg.k") : null;
  if (cassette) {
    const from = rectOf(cassette);
    view.motion.fly(cassette, from, rectOf(row.tape), 620, () => mark(row.link, "is-loaded", false));
  } else {
    mark(row?.link, "is-loaded", false);
  }
  view.motion?.resetDeck(deck);
}

function openEpisode(view, detail) {
  const episode = detail.episode, id = episode.id, motion = view.motion;
  const live = Boolean(motion) && view.root.isConnected;
  motion?.finishFlights();
  const row = view.rows.get(id) ?? null, wasSplit = view.mode === "split";
  let from = null;
  if (live && row) {
    if (wasSplit) row.link.scrollIntoView({ block: "nearest" });
    from = rectOf(row.cassette);
  }
  eject(view, live);

  const deck = view.ctx.players.get(episode);
  view.openId = id;
  view.deck = deck;
  view.message = null;
  view.detailKey = null;
  refreshPost(view, detail);
  view.pane.replaceChildren(deck, view.post);
  view.pane.setAttribute("aria-hidden", "false");
  if (view.pane.scrollTop) view.pane.scrollTop = 0;
  setMode(view, "split", row?.link);
  mark(row?.link, "is-loaded", true);
  if (!live) return;

  motion.measureDeck();
  view.stale = false;
  view.post.classList.remove("is-in");
  void view.post.offsetWidth;
  view.post.classList.add("is-in");
  const well = deck.querySelector(".well"), target = deck.querySelector("svg.k");
  if (!from || !well || !target) return;
  well.classList.add("is-empty");
  const to = rectOf(target);
  if (!wasSplit) { // der Beitrag fährt noch herein: das Ziel ist sein Platz am Ende der Fahrt
    const pane = view.pane.getBoundingClientRect();
    to.left -= pane.left - (window.innerWidth - pane.width);
  }
  motion.fly(row.cassette, from, to, wasSplit ? 680 : 820, () => {
    well.classList.remove("is-empty", "thunk");
    void well.offsetWidth;
    well.classList.add("thunk");
    if (view.deck === deck) deck.querySelector(".deck-tape")?.focus({ preventScroll: true });
  });
}

function closePane(view) {
  const motion = view.motion, live = Boolean(motion) && view.root.isConnected;
  motion?.finishFlights();
  const id = view.openId, deck = view.deck, row = id === null ? null : view.rows.get(id) ?? null;
  let cassette = null, from = null;
  if (deck && id !== null) {
    view.heard.set(id, deck.deck?.progress() ?? 0);
    deck.deck?.pause();
    if (row) setTape(row.cassette, view.heard.get(id));
    if (live && row) {
      cassette = deck.querySelector("svg.k");
      from = cassette ? rectOf(cassette) : null;
    }
  }
  const places = setMode(view, "index", row?.link);
  const to = from ? places?.get(row.tape) : null;
  if (to) {
    const well = deck.querySelector(".well");
    well?.classList.add("is-empty");
    motion.fly(cassette, from, to, 820, () => {
      mark(row.link, "is-loaded", false);
      well?.classList.remove("is-empty");
      motion.resetDeck(deck);
      if (view.openId === null && view.root.isConnected) row.link.focus({ preventScroll: true });
    });
  } else {
    mark(row?.link, "is-loaded", false);
    motion?.resetDeck(deck);
  }
  view.pane.setAttribute("aria-hidden", "true");
  view.openId = null;
  view.deck = null;
  view.detailKey = null;
  view.message = null;
  if (!live) view.pane.replaceChildren();
}

/** Lade- oder Fehlerzustand statt Deck und Beitrag. */
function showMessage(view, id, kind, build) {
  const key = `${id}:${kind}`;
  if (view.message === key) return;
  view.motion?.finishFlights();
  eject(view, false);
  view.openId = null;
  view.deck = null;
  view.detailKey = null;
  view.message = key;
  view.pane.replaceChildren(el("div", { class: "pane-message" },
    el("a", { class: "back-link", href: buildRoute("episodes") }, icon("arrow_back"), "Alle Folgen"),
    build()));
  view.pane.setAttribute("aria-hidden", "false");
  setMode(view, "split", view.rows.get(id)?.link);
}

/** Zurück in den Ausgangszustand, ohne Bewegung (Bereich verlassen). */
function reset(view) {
  view.motion?.finishFlights();
  if (view.openId !== null && view.deck) {
    view.heard.set(view.openId, view.deck.deck?.progress() ?? 0);
    const row = view.rows.get(view.openId);
    if (row) setTape(row.cassette, view.heard.get(view.openId));
    mark(row?.link, "is-loaded", false);
  }
  view.motion?.resetDeck(view.deck);
  view.pane.replaceChildren();
  view.pane.setAttribute("aria-hidden", "true");
  view.mode = "index";
  view.openId = null;
  view.deck = null;
  view.detailKey = null;
  view.message = null;
  view.stale = true;
  view.motion?.clearView();
}

/** Füllt den Beitrag; ein inhaltsgleiches Detail zeichnet nicht neu, damit Scrollstand und Einblendung bleiben. */
function refreshPost(view, detail) {
  const items = view.items ?? [], episode = detail.episode;
  const at = items.findIndex((item) => item.id === episode.id);
  const newer = at > 0 ? items[at - 1] : null, older = at >= 0 && at < items.length - 1 ? items[at + 1] : null;
  const navKey = view.items ? `${newer?.id ?? "-"}|${older?.id ?? "-"}` : null;
  const detailKey = JSON.stringify(detail);
  if (detailKey === view.detailKey && navKey === view.navKey) return;
  view.detailKey = detailKey;
  view.navKey = navKey;
  view.stale = true;

  const info = cassetteInfo(episode), ctx = view.ctx, id = episode.id;
  const topics = Array.isArray(detail.topics) ? detail.topics : [];
  const sections = topics.map((t, i) => topic(t, i, ctx));
  const barcode = el("div", { class: "barcode", "aria-hidden": "true" });
  bars(barcode, id * 13, 40);
  const spec = (label, value) => el("div", {}, el("dt", {}, label), el("dd", {}, value));

  view.post.replaceChildren(
    el("dl", { class: "specs" },
      spec("Datum", info.date),
      spec("Art", episode.isNothing ? "Flaute" : episode.kind === "SHORT" ? "Kurzfolge" : "Folge"),
      spec("Laufzeit", episode.durationSeconds ? `${formatDuration(episode.durationSeconds)} min` : "–"),
      spec("Themen", topicCountLabel(episode.topicCount))),
    el("header", { class: "post-head" }, el("p", { class: "eyebrow" }, el("i"), `Folge ${info.no} · Seite A`)),
    el("div", { class: "post-grid" },
      el("div", { class: "post-main" },
        el("h1", {}, episode.title),
        episode.hook ? el("p", { class: "lead" }, episode.hook) : null,
        el("div", { class: "badges" }, episodeBadges(episode).map(badge)),
        episode.isNothing ? el("p", { class: "post-note" }, icon("bedtime"), "Diesmal gab es nichts Berichtenswertes.") : null,
        notes(detail.notes),
        el("div", { class: "post-body" }, sections, script(detail.script)),
        el("footer", { class: "post-foot" },
          el("div", { class: "docline" },
            el("div", {}, el("p", { class: "eyebrow" }, "Dokument Nr."), el("p", { class: "doc-no" }, `MS.${info.no}${info.year ? `.${info.year}` : ""}`)),
            barcode, el("i", { class: "sq" })),
          view.items ? el("nav", { class: "np", "aria-label": "Weitere Folgen" }, neighbour(newer, "newer"), neighbour(older, "older")) : null)),
      el("aside", { class: "side" },
        sections.length > 0 ? [
          el("h2", { class: "label" }, "Inhalt der Folge"),
          el("ol", { class: "chapters" }, topics.map((t, i) => el("li", {},
            el("button", { type: "button", onclick: () => view.motion?.scrollToSection(sections[i]) },
              el("span", { class: "ch-no" }, String(i + 1).padStart(2, "0")), el("span", { class: "ch-name" }, t.title))))),
        ] : null,
        el("h2", { class: "label" }, "Mitnehmen"),
        el("div", { class: "take" },
          el("button", { class: "button btn-wide", type: "button", onclick: () => ctx.actions.openFolder(id) },
            el("span", {}, "Ordner öffnen"), el("small", {}, typeof detail.exportPath === "string" && detail.exportPath ? detail.exportPath : "Ordner mit der MP3"),
            icon("folder_open")),
          el("a", { class: "button btn-wide", href: buildRoute("overview", "run", episode.runId) },
            el("span", {}, "Lauf ansehen"), el("small", {}, `Lauf ${episode.runId}`), sprite("i-arrow", null)),
          el("button", { class: "button btn-wide button--danger", type: "button", onclick: () => ctx.actions.deleteEpisode(id, episode.title) },
            el("span", {}, "Folge löschen"), el("small", {}, "Die Kopie im Ausgabeordner bleibt"), icon("delete"))))));
}

function neighbour(episode, direction) {
  const label = direction === "newer" ? "Neuere Folge" : "Ältere Folge";
  if (!episode) {
    return el("span", { class: `nextprev is-none ${direction}` },
      el("span", { class: "np-dir" }, label),
      el("span", { class: "np-title" }, direction === "newer" ? "Das ist die neueste Folge." : "Hier endet das Archiv."));
  }
  return el("a", { class: `nextprev ${direction}`, href: buildRoute("episodes", episode.id) },
    el("span", { class: "np-dir" }, label),
    el("span", { class: "np-no" }, cassetteInfo(episode).no),
    el("span", { class: "np-title" }, episode.title),
    sprite(direction === "newer" ? "i-arrow-l" : "i-arrow", null));
}

function notes(items) {
  if (!items?.length) return null;
  return el("section", { class: "post-notes" }, el("h2", { class: "label" }, "Hinweise zum Lauf"),
    el("ul", { class: "notes" }, items.map((note) => el("li", {}, note))));
}

function ratingButtons(t, ctx) {
  const button = (value, glyph, label) => el("button", {
    class: `rating__button${t.rating === value ? " rating__button--active" : ""}`, type: "button",
    "aria-pressed": String(t.rating === value), "aria-label": label, title: label,
    onclick: () => ctx.actions.rateTopic(t.id, nextRating(t.rating, value)),
  }, icon(glyph));
  return el("div", { class: "rating", role: "group", "aria-label": "Thema bewerten" },
    button("UP", "thumb_up", "Gefällt mir – mehr davon"),
    button("DOWN", "thumb_down", "Gefällt mir nicht – weniger davon"));
}

function topic(t, position, ctx) {
  const image = safeHttpUrl(t.imageUrl);
  const facts = topicFacts(t);
  const questions = topicQuestions(t);
  const links = topicLinks(t);
  const sources = topicSources(t);
  const suggestion = topicSuggestion(t);
  return el("section", { class: "topic", id: `topic-${t.id}` },
    el("div", { class: "topic__head" }, el("span", { class: "topic__no" }, String(position + 1).padStart(2, "0")), topicBadges(t).map(badge)),
    el("h2", { class: "topic__title" }, t.title),
    image ? el("figure", { class: "fig" }, el("div", { class: "fig-frame" },
      el("img", { class: "topic__image", src: image, alt: "", loading: "lazy", referrerpolicy: "no-referrer" }),
      el("span", { class: "fig-no" }, `Abb. ${position + 1}`))) : null,
    el("div", { class: "topic__body" },
      el("p", {}, t.summary),
      facts.length ? el("div", {}, el("h4", {}, "Belege"),
        el("ul", { class: "facts" }, facts.map((f) => el("li", {}, f.text, f.url ? [" ", externalLink(f.url, icon("open_in_new"))] : null)))) : null,
      questions.length ? el("div", {}, el("h4", {}, "Offene Fragen"), el("ul", {}, questions.map((q) => el("li", {}, q)))) : null,
      suggestion ? el("div", { class: "suggestion" }, el("h4", {}, icon("tips_and_updates"), " Einsatzvorschlag",
        suggestion.project ? ` für ${suggestion.project}` : ""),
        suggestion.area ? el("p", { class: "muted" }, suggestion.area) : null,
        el("p", {}, suggestion.idea),
        suggestion.benefit ? el("p", { class: "muted" }, suggestion.benefit) : null) : null,
      links.length ? el("div", { class: "links" }, links.map((l) => externalLink(l.url, icon(l.icon), " ", l.label))) : null,
      sources.length ? el("div", { class: "sources muted" }, "Quellen: ",
        sources.map((s, i) => [i > 0 ? " · " : null, externalLink(s.url, s.label)])) : null,
      ratingButtons(t, ctx)));
}

function script(value) {
  const lines = scriptLines(value);
  if (lines.length === 0) return null;
  return el("details", { class: "script" },
    el("summary", {}, el("h3", {}, "Skript")),
    el("div", { class: "script__lines" }, lines.map((line) => el("p", { class: `script__line script__line--${line.speaker ?? "closing"}` },
      line.speaker ? el("span", { class: "script__speaker" }, `Sprecher ${line.speaker}`) : null,
      line.text))));
}
