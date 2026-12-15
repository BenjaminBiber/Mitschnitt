// Folgen als Archiv: unter #/episodes stehen die Kassetten in Reihen; #/episodes/<id> legt eine Folge ins Deck und zeigt
// rechts den Beitrag mit Hook, Themen, Skript und Lauf-Hinweisen. Die Ansicht behält ihre Knoten, damit Kassettenflug,
// Scrollstand und eine laufende Folge ein Neuzeichnen überstehen.
import { el, icon, badge, sprite, externalLink, emptyState, loadingState, errorState } from "../ui.js";
import { buildRoute } from "../router.js";
import { openLightbox } from "../lightbox.js";
import { disclosure } from "../controls.js";
import { formatDuration } from "../format.js";
import { closeDialog, openDialog } from "../dialog.js";
import { blockKindInfo, blockOptionsForUrls } from "../blocklist-format.js";
import {
  episodeBadges, isBrief, missingChannelsText, nextRating, safeHttpUrl, scriptLines, topicBadges, topicBackground, topicChannel, topicCountLabel, topicFacts, topicLinks, topicMixLabel, topicQuestions, topicSources, topicSuggestion,
} from "../episode-format.js";
import { barcodeBars, buildCassette, cassetteInfo, setTape } from "../cassette.js";
import { canAnimate, createMotion, rectOf } from "../archive-motion.js";
import { hasHandedTape, loadTape3d, takeTape, onMaterialMode, onTape3dMode } from "../tape-art.js";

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
  foot.node = el("footer", { class: "foot" }, el("div", { class: "foot-id" }, foot.doc, foot.barcode, foot.note));
  const index = el("div", { class: "index" });
  const thumb = el("i");
  const post = el("article", { class: "post" });
  const pane = el("aside", { class: "pane", "aria-label": "Eingelegte Folge", "aria-hidden": "true" });
  view = {
    ctx, list, foot, index, thumb, post, pane,
    root: el("div", { class: "archive" }, index, el("div", { class: "strip", "aria-hidden": "true" }, thumb), pane),
    rows: new Map(), items: null, listKey: null, heard: new Map(),
    mode: "index", openId: null, deck: null, detailKey: null, navKey: null, message: null, stale: true, motion: null,
    tape3d: null, watch: null, openInfo: null, wantId: null, pendingOpen: null,
  };
  if (canAnimate()) {
    view.motion = createMotion(view, () => view.deck);
    document.addEventListener("keydown", (event) => onKey(view, event));
    load3d(view);
    onTape3dMode((on) => (on ? load3d(view) : drop3d(view)));
    onMaterialMode((on) => { // Material-Ansicht wechselt: die Standbilder der Reihen neu holen; beim Einschalten füllen sie sich wie das Deck von unten
      for (const [id, row] of view.rows) {
        row.shot = undefined;
        dress(view, row, id, false, on);
      }
    });
    view.pane.addEventListener("scroll", () => view.tape3d?.stage.refresh(), { passive: true });   // das Deck klappt beim Lesen zusammen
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

/* ───────── 3D ───────── */

/** Lädt Kassette und Spieler als 3D-Modell nach; ohne WebGL 2 und in der 2D-Ansicht bleibt es bei den SVG-Kassetten. */
function load3d(view) {
  loadTape3d().then((tape3d) => {
    if (!tape3d) return;
    view.tape3d = tape3d;
    // Standbilder entstehen erst, wenn eine Reihe in Sicht kommt.
    view.watch = new IntersectionObserver((entries) => {
      for (const entry of entries) {
        if (!entry.isIntersecting) continue;
        const id = Number(entry.target.dataset.id);
        dress(view, view.rows.get(id), id, true);
      }
    }, { root: view.index, rootMargin: "400px" });
    watchRows(view);
    if (view.deck && view.openInfo && view.root.isConnected) { // eine Folge liegt schon im Deck
      tape3d.stage.attach(view.deck, view.openInfo);
      tape3d.stage.settle();
      view.motion?.measureDeck();
    }
  });
}

/** Wechsel auf die 2D-Ansicht: Bühne aus dem Deck nehmen und die Standbilder der Reihen entfernen; darunter stehen die SVG-Kassetten. */
function drop3d(view) {
  if (!view.tape3d) return;
  finishFlights(view);
  view.tape3d.stage.detach();
  view.tape3d = null;
  view.watch?.disconnect();
  view.watch = null;
  for (const row of view.rows.values()) {
    for (const img of row.tape.querySelectorAll("img")) img.remove();
    row.tape.classList.remove("has-3d");
    row.img = null;
    row.shot = undefined;
    row.seen = false;
  }
}

function watchRows(view) {
  if (!view.watch) return;
  view.watch.disconnect();
  for (const row of view.rows.values()) view.watch.observe(row.link);
}

/** Legt das 3D-Standbild der Kassette mit ihrem Bandstand über die SVG-Kassette der Reihe; seen holt es sofort. */
function dress(view, row, id, seen = false, pour = false) {
  if (!view.tape3d || !row) return;
  if (seen) row.seen = true;
  if (!row.seen) return;
  const p = view.heard.get(id) ?? 0;
  if (row.shot === p) return;
  row.shot = p;
  if (!row.img) {
    row.img = el("img", { class: "k3", alt: "", draggable: "false" });
    row.tape.append(row.img);
    row.tape.classList.add("has-3d");
  }
  const url = view.tape3d.snapshot(row.info, p);
  if (pour && row.img.getAttribute("src") && typeof row.img.animate === "function" && !window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
    // Das neue Bild liegt über dem alten und wird von unten nach oben aufgedeckt, im Takt mit dem Füllstand im Deck.
    const over = el("img", { class: "k3", alt: "", draggable: "false", src: url });
    row.tape.append(over);
    const img = row.img, done = () => { img.src = url; over.remove(); };
    over.animate([{ clipPath: "inset(100% 0 0 0)" }, { clipPath: "inset(0 0 0 0)" }], { duration: view.tape3d.pourMs ?? 4600, easing: "cubic-bezier(.3,.15,.7,.85)" }).finished.then(done, done);
    return;
  }
  row.img.src = url;
}

/** Was die Reihe zeigt: das 3D-Standbild, sonst die SVG-Kassette. */
const art = (row) => row.img ?? row.cassette;
/** Beendet laufende Flüge sofort, die der SVG-Kassetten und die der 3D-Bühne. */
function finishFlights(view) {
  view.motion?.finishFlights();
  view.tape3d?.stage.finishFlights();
}
/** Die 3D-Bühne, wenn sie in diesem Deck steckt. */
const stageOf = (view, deck) => (deck && view.tape3d?.stage.owner === deck ? view.tape3d.stage : null);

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
  watchRows(view);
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
  return { key, node: el("li", { class: "row-wrap" }, link), link, tape, cassette, info };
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
  view.wantId = id;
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
  if (view.openId === null && view.pendingOpen !== id && !hasHandedTape(id) && (!view.motion || !view.root.isConnected || !view.rows.has(id))) {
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
  const row = view.rows.get(id) ?? null, stage = stageOf(view, deck);
  view.heard.set(id, deck.deck?.progress() ?? 0);
  deck.deck?.pause();
  const flies = Boolean(stage && live && row);
  if (row) {
    setTape(row.cassette, view.heard.get(id));
    if (!flies) dress(view, row, id, true);
  }
  const cassette = live && row && !stage ? deck.querySelector("svg.k") : null;
  if (flies) { // die 3D-Kassette fliegt selbst zurück; ihr Standbild mit dem neuen Bandstand entsteht erst bei der Landung, damit der Start nicht stockt
    stage.flyOut(rectOf(row.tape), 620, () => {
      dress(view, row, id, true);
      mark(row.link, "is-loaded", false);
    });
  } else if (cassette) {
    view.motion.fly(cassette, rectOf(cassette), rectOf(row.tape), 620, () => mark(row.link, "is-loaded", false));
  } else {
    mark(row?.link, "is-loaded", false);
    stage?.clear();
  }
  view.motion?.resetDeck(deck);
}

function openEpisode(view, detail) {
  const episode = detail.episode, id = episode.id, motion = view.motion;
  if (motion && !view.root.isConnected) {
    // Die Ansicht hängt noch nicht im Fenster (Wechsel aus einem anderen Bereich, Folge schon geladen): Ohne Maße gäbe es
    // weder Flug noch Bühne. Eingelegt wird deshalb im nächsten Bild, wenn die Seite steht.
    if (view.pendingOpen === id) return;
    view.pendingOpen = id;
    requestAnimationFrame(() => {
      if (view.pendingOpen !== id) return;
      view.pendingOpen = null;
      if (!view.root.isConnected || view.wantId !== id || view.openId === id) return;
      openEpisode(view, detail);
      motion.applyView(view.mode);
    });
    return;
  }
  view.pendingOpen = null;
  const live = Boolean(motion) && view.root.isConnected;
  finishFlights(view);
  const row = view.rows.get(id) ?? null, wasSplit = view.mode === "split";
  // Von der Übersicht geöffnet: Die Kassette startet dort, wo sie eben noch stand, nicht in ihrer Reihe.
  const handed = takeTape(id);
  let from = null;
  if (live && handed) {
    from = handed;
  } else if (live && row) {
    if (wasSplit) row.link.scrollIntoView({ block: "nearest" });
    dress(view, row, id, true);
    from = rectOf(art(row));
  }
  eject(view, live);

  const deck = view.ctx.players.get(episode);
  view.openId = id;
  view.deck = deck;
  view.openInfo = cassetteInfo(episode);
  view.message = null;
  view.detailKey = null;
  refreshPost(view, detail);
  view.pane.replaceChildren(deck, view.post);
  view.pane.setAttribute("aria-hidden", "false");
  if (view.pane.scrollTop) view.pane.scrollTop = 0;
  setMode(view, "split", row?.link);
  mark(row?.link, "is-loaded", true);
  const stage = view.tape3d?.stage ?? null;
  stage?.attach(deck, view.openInfo);
  if (!live) {
    stage?.settle();
    return;
  }

  motion.measureDeck();
  view.stale = false;
  view.post.classList.remove("is-in");
  void view.post.offsetWidth;
  view.post.classList.add("is-in");
  const well = deck.querySelector(".well"), target = deck.querySelector("svg.k");
  if (stage) { // die Kassette hebt als 3D-Körper aus der Reihe ab und fliegt bis in die Klappe
    // Solange der Beitrag hereinfährt, steht das Deck noch rechts von seinem Endplatz; die Kassette zielt trotzdem schon dorthin.
    const drift = () => { const pane = view.pane.getBoundingClientRect(); return pane.left - (window.innerWidth - pane.width); };
    if (from) stage.flyIn(from, wasSplit ? 760 : 900, () => { if (view.deck === deck) deck.querySelector(".deck-tape")?.focus({ preventScroll: true }); }, drift);
    else stage.settle();
    return;
  }
  if (!from || !row || !well || !target) return;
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
  finishFlights(view);
  const id = view.openId, deck = view.deck, row = id === null ? null : view.rows.get(id) ?? null, stage = stageOf(view, deck);
  let cassette = null, from = null;
  if (deck && id !== null) {
    view.heard.set(id, deck.deck?.progress() ?? 0);
    deck.deck?.pause();
    if (row) {
      setTape(row.cassette, view.heard.get(id));
      if (!(stage && live)) dress(view, row, id, true);
    }
    if (live && row && !stage) {
      cassette = deck.querySelector("svg.k");
      from = cassette ? rectOf(cassette) : null;
    }
  }
  const places = setMode(view, "index", row?.link);
  const home = stage && live && row ? places?.get(row.tape) : null, to = from ? places?.get(row.tape) : null;
  if (home) { // die 3D-Kassette steigt aus der Klappe und fliegt an ihren Platz in der Liste
    stage.flyOut(home, 820, () => {
      dress(view, row, id, true); // Standbild mit dem neuen Bandstand erst jetzt, damit der Start nicht stockt
      mark(row.link, "is-loaded", false);
      motion.resetDeck(deck);
      if (view.openId !== null) return;
      stage.detach();
      if (view.root.isConnected) row.link.focus({ preventScroll: true });
    });
  } else if (to) {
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
    stage?.clear();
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
  finishFlights(view);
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
  finishFlights(view);
  if (view.openId !== null && view.deck) {
    view.heard.set(view.openId, view.deck.deck?.progress() ?? 0);
    const row = view.rows.get(view.openId);
    if (row) {
      setTape(row.cassette, view.heard.get(view.openId));
      dress(view, row, view.openId);
    }
    mark(row?.link, "is-loaded", false);
  }
  view.tape3d?.stage.detach();
  view.motion?.resetDeck(view.deck);
  view.pane.replaceChildren();
  view.pane.setAttribute("aria-hidden", "true");
  view.mode = "index";
  view.openId = null;
  view.deck = null;
  view.detailKey = null;
  view.message = null;
  view.pendingOpen = null;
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
      spec("Themen", topics.length > 0 ? topicMixLabel(topics) : topicCountLabel(episode.topicCount))),
    el("div", { class: "post-grid" },
      el("div", { class: "post-main" },
        el("h1", {}, episode.title),
        episode.hook ? el("p", { class: "lead" }, episode.hook) : null,
        el("div", { class: "badges" }, episodeBadges(episode).map(badge)),
        episode.isNothing ? el("p", { class: "post-note" }, icon("bedtime"), "Diesmal gab es nichts Berichtenswertes.") : null,
        notes(detail.notes),
        missingChannelsText(detail.missingChannels) ? el("p", { class: "muted", "data-role": "missing-channels" }, missingChannelsText(detail.missingChannels)) : null,
        el("div", { class: "post-body" }, sections, script(detail.script)),
        el("footer", { class: "post-foot" },
          el("div", { class: "docline" },
            el("div", {}, el("p", { class: "doc-no" }, `MS.${info.no}${info.year ? `.${info.year}` : ""}`)),
            barcode, el("i", { class: "sq" })),
          view.items ? el("nav", { class: "np", "aria-label": "Weitere Folgen" }, neighbour(newer, "newer"), neighbour(older, "older")) : null)),
      el("aside", { class: "side" },
        sections.length > 0 ? [
          el("h2", { class: "label" }, "Inhalt der Folge"),
          el("ol", { class: "chapters" }, topics.map((t, i) => el("li", { class: isBrief(t) ? "is-brief" : null },
            el("button", { type: "button", onclick: () => view.motion?.scrollToSection(sections[i]) },
              el("span", { class: "ch-no" }, String(i + 1).padStart(2, "0")), el("span", { class: "ch-name" }, startsBlock(topics, i) ? el("small", { class: "ch-channel" }, topicChannel(t)) : null, t.title))))),
        ] : null,
        el("h2", { class: "label" }, "Mitnehmen"),
        el("div", { class: "take" },
          el("button", { class: "button btn-wide", type: "button", onclick: () => ctx.actions.openFolder(id) },
            el("span", {}, "Ordner öffnen"), el("small", {}, typeof detail.exportPath === "string" && detail.exportPath ? detail.exportPath : "Ordner mit der MP3"),
            icon("folder_open")),
          telegramButton(ctx, id),
          el("a", { class: "button btn-wide", href: buildRoute("overview", "run", episode.runId) },
            el("span", {}, "Lauf ansehen"), el("small", {}, `Lauf ${episode.runId}`), sprite("i-arrow", null)),
          el("button", { class: "button btn-wide button--danger", type: "button", onclick: () => ctx.actions.deleteEpisode(id, episode.title) },
            el("span", {}, "Folge löschen"), el("small", {}, "Die Kopie im Ausgabeordner bleibt"), icon("delete"))))));
}

/** „An Telegram senden“; ohne verbundenen Chat meldet die App, wo man ihn verbindet. */
function telegramButton(ctx, id) {
  // Die Einstellungen sind erst geladen, wenn man sie einmal geöffnet hat; bis dahin ein neutraler Text.
  const settings = ctx.store?.get().settings?.data;
  const telegram = settings?.telegram;
  const chat = telegram?.chatId !== null && telegram?.chatId !== undefined ? (telegram.chatName || "verbundener Chat") : null;
  const hint = !settings ? "an den verbundenen Chat" : chat ? `an ${chat}` : "Chat unter Einstellungen › Telegram verbinden";
  const button = el("button", {
    class: "button btn-wide", type: "button",
    onclick: async () => {
      button.disabled = true;
      try {
        await ctx.actions.sendToTelegram(id);
      } finally {
        button.disabled = false;
      }
    },
  },
  el("span", {}, "An Telegram senden"), el("small", {}, hint), icon("send"));
  return button;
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

// Grund zum Daumen runter, freiwillig. Mit Grund wertet das Vorsortieren nur ab, worauf er zutrifft, statt des Themas.
function ratingReason(t, ctx) {
  if (t.rating !== "DOWN") return null;
  const id = `rating-reason-${t.id}`;
  const input = el("input", {
    class: "input", id, type: "text", maxlength: "300", value: t.ratingReason ?? "",
    placeholder: "z. B. Maschine zu groß für meinen Betrieb",
  });
  return el("form", {
    class: "field rating-reason", "data-topic": t.id,
    onsubmit: (event) => {
      event.preventDefault();
      ctx.actions.rateTopic(t.id, "DOWN", input.value.trim() || null);
    },
  },
  el("label", { class: "field__label", for: id }, "Was hat nicht gepasst? (freiwillig)"),
  el("div", { class: "field__row" }, input,
    el("button", { class: "button button--secondary", type: "submit" }, t.ratingReason ? "Grund ändern" : "Grund speichern")),
  el("small", { class: "field__hint" }, t.ratingReason
    ? "Künftige Folgen meiden, was auf diesen Grund passt. Das Thema selbst bleibt gleich gewichtet."
    : "Mit Grund meiden künftige Folgen genau das, nicht das ganze Thema."));
}

// Abbildung grau in der Spalte; ein Klick öffnet sie im Vollbild und in Farbe (js/lightbox.js).
function figure(src, position, title) {
  const no = `Abb. ${position + 1}`;
  const img = el("img", { class: "topic__image", src, alt: "", loading: "lazy", referrerpolicy: "no-referrer" });
  return el("figure", { class: "fig" },
    el("button", {
      class: "fig-frame", type: "button", "aria-label": `${no} im Vollbild zeigen`, title: "Im Vollbild zeigen",
      onclick: () => openLightbox({ src, caption: `${no} · ${title}`, from: img }),
    }, img, el("span", { class: "fig-no" }, no), el("span", { class: "fig-zoom", "aria-hidden": "true" }, icon("open_in_full"))));
}

const more = (glyph, label, count) => el("span", { class: "topic__more-label" }, icon(glyph), label, el("small", {}, String(count)));

// Einsatzidee als Kachel: Kopf mit Projekt, die Idee groß, darunter „Wo“ und „Was es bringt“ nebeneinander.
function idea(s) {
  return el("article", { class: "idea" },
    el("header", { class: "idea__head" },
      el("span", { class: "idea__kind" }, icon("tips_and_updates"), "Einsatzidee"),
      s.project ? el("span", { class: "idea__project" }, "für ", el("b", {}, s.project)) : null),
    el("p", { class: "idea__text" }, s.idea),
    s.area || s.benefit ? el("dl", { class: "idea__facts" },
      s.area ? el("div", {}, el("dt", {}, "Wo"), el("dd", {}, s.area)) : null,
      s.benefit ? el("div", {}, el("dt", {}, "Was es bringt"), el("dd", {}, s.benefit)) : null) : null);
}

/** Der Kanal wechselt an dieser Stelle; das Inhaltsverzeichnis nennt ihn nur dort. */
const startsBlock = (topics, i) => topicChannel(topics[i]) !== null && (i === 0 || topicChannel(topics[i - 1]) !== topicChannel(topics[i]));

function topic(t, position, ctx) {
  const image = safeHttpUrl(t.imageUrl);
  const facts = topicFacts(t);
  const background = topicBackground(t);
  const questions = topicQuestions(t);
  const links = topicLinks(t);
  const sources = topicSources(t);
  const suggestion = topicSuggestion(t);
  return el("section", { class: `topic${isBrief(t) ? " topic--brief" : ""}`, id: `topic-${t.id}` },
    el("div", { class: "topic__head" }, el("span", { class: "topic__no" }, String(position + 1).padStart(2, "0")),
      topicChannel(t) ? el("span", { class: "topic__channel" }, topicChannel(t)) : null, topicBadges(t).map(badge)),
    el("h2", { class: "topic__title" }, t.title),
    image && !isBrief(t) ? figure(image, position, t.title) : null,
    el("div", { class: "topic__body" },
      el("p", {}, t.summary),
      suggestion ? idea(suggestion) : null,
      // Belege, Hintergrund und offene Fragen braucht man selten beim ersten Lesen: eingeklappt, mit Anzahl.
      // Hintergrund ist Einordnung aus allgemeinen Quellen, nicht die Meldung: eigener Abschnitt.
      facts.length || background.length || questions.length ? el("div", { class: "topic__more" },
        facts.length ? disclosure(more("fact_check", "Belege", facts.length),
          el("ul", { class: "facts" }, facts.map((f) => el("li", {}, f.text, f.url ? [" ", externalLink(f.url, icon("open_in_new"))] : null)))) : null,
        background.length ? disclosure(more("menu_book", "Hintergrund", background.length),
          el("ul", { class: "facts background" }, background.map((b) => el("li", {},
            el("b", {}, b.question), " ", b.answer, " ", externalLink(b.url, icon("open_in_new")))))) : null,
        questions.length ? disclosure(more("help_outline", "Offene Fragen", questions.length),
          el("ul", {}, questions.map((q) => el("li", {}, q)))) : null) : null,
      links.length ? el("div", { class: "links" }, links.map((l) => externalLink(l.url, icon(l.icon), " ", l.label))) : null,
      sources.length ? el("div", { class: "sources muted" }, "Quellen: ",
        sources.map((s, i) => [i > 0 ? " · " : null, externalLink(s.url, s.label)])) : null,
      el("div", { class: "topic__actions" }, ratingButtons(t, ctx), blockButton(t, [...sources, ...facts, ...background, ...links], ctx)),
      ratingReason(t, ctx)));
}

// „Quelle sperren“ an einem Thema: bietet Domains und Konten aus allem an, was der Beitrag verwendet – Fundstellen,
// Belege, Hintergrund und Links –, auch wenn sie nicht unter „Quellen“ eingetragen sind.
function blockButton(t, used, ctx) {
  const options = blockOptionsForUrls(used.map((item) => item.url));
  if (options.length === 0 || !ctx.actions.addBlock) return null;
  return el("button", {
    class: "button button--secondary topic__block", type: "button", "data-action": "topic-block", "data-topic": t.id,
    title: "Domain oder Konto dieses Themas sperren", onclick: () => openTopicBlockDialog(t, options, ctx),
  }, icon("block"), "Quelle sperren");
}

function openTopicBlockDialog(t, options, ctx) {
  const error = el("p", { class: "form-error", role: "alert", hidden: true });
  const choose = async (option) => {
    const message = await ctx.actions.addBlock({ kind: option.kind, value: option.value });
    if (!message) return closeDialog();
    error.textContent = message;
    error.hidden = false;
  };
  return openDialog({
    title: "Quelle sperren",
    intro: `Was soll aus „${t.title}“ künftig nicht mehr vorkommen? Diese Folge bleibt, wie sie ist; die Sperre gilt ab dem nächsten Lauf.`,
    body: [
      el("ul", { class: "block-options" }, options.map((option) => el("li", {},
        el("button", { class: "button button--secondary", type: "button", "data-action": "block-option", onclick: () => choose(option) },
          icon("block"), el("strong", {}, option.label), el("span", { class: "muted" }, blockKindInfo(option.kind).label))))),
      error,
    ],
    footer: [el("button", { class: "button button--secondary", type: "button", onclick: closeDialog }, "Abbrechen")],
    returnFocus: `[data-action=topic-block][data-topic="${t.id}"]`,
  });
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
