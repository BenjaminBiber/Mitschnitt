// Folgen: Karten unter #/episodes, Detail unter #/episodes/<id> mit Player, Hook, Themen, Skript und Lauf-Hinweisen.
import { el, icon, badge, externalLink, emptyState, loadingState, errorState } from "../ui.js";
import { buildRoute } from "../router.js";
import { formatDateTime, formatDuration } from "../format.js";
import {
  episodeBadges, nextRating, safeHttpUrl, scriptLines, topicBadges, topicCountLabel, topicFacts, topicLinks, topicQuestions, topicSources, topicSuggestion,
} from "../episode-format.js";

const episodeId = (route) => (route.params.length > 0 ? Number(route.params[0]) : null);

export const episodesView = {
  /** Zustandsteile, deren Änderung die Ansicht neu zeichnet. */
  keys: (route) => (episodeId(route) ? ["episode"] : ["episodes"]),

  enter(ctx, route) {
    const id = episodeId(route);
    if (id) ctx.actions.loadEpisode(id);
    else ctx.actions.loadEpisodes();
  },

  render(state, ctx) {
    const id = episodeId(state.route);
    return id ? renderDetail(state.episode, id, ctx) : renderList(state.episodes, ctx);
  },
};

function renderList(loadable, ctx) {
  const items = loadable?.data?.items;
  if (!items) {
    if (loadable?.status === "error") {
      return errorState(`Folgen nicht verfügbar: ${loadable.error.message}`, { label: "Erneut versuchen", run: ctx.actions.loadEpisodes });
    }
    return loadingState("Lade Folgen …");
  }
  if (items.length === 0) {
    return emptyState("Noch keine Folge – jetzt erzeugen", { label: "Folge jetzt erzeugen", run: ctx.actions.startRun });
  }
  return el("div", { class: "cards" }, items.map(card));
}

function card(episode) {
  return el("a", { class: "card card--link", href: buildRoute("episodes", episode.id) },
    el("div", { class: "card__body" },
      el("div", { class: "card__meta" },
        el("span", {}, formatDateTime(episode.createdAt)),
        episode.durationSeconds ? el("span", {}, icon("schedule"), " ", formatDuration(episode.durationSeconds)) : null,
        el("span", {}, topicCountLabel(episode.topicCount))),
      el("h2", { class: "card__title" }, episode.title),
      episode.hook ? el("p", { class: "card__hook" }, episode.hook) : null,
      el("div", { class: "badges" }, episodeBadges(episode).map(badge))));
}

function renderDetail(loadable, id, ctx) {
  const back = el("a", { class: "back-link", href: buildRoute("episodes") }, icon("arrow_back"), "Alle Folgen");
  const detail = loadable?.data?.episode?.id === id ? loadable.data : null;
  if (!detail) {
    if (loadable?.status === "error") {
      const retry = loadable.error.code === "NOT_FOUND" ? null : { label: "Erneut versuchen", run: () => ctx.actions.loadEpisode(id) };
      return el("div", { class: "detail" }, back, errorState(loadable.error.message, retry));
    }
    return el("div", { class: "detail" }, back, loadingState("Lade Folge …"));
  }

  const episode = detail.episode;
  return el("article", { class: "detail" },
    back,
    el("header", { class: "detail__head" },
      el("div", { class: "card__meta" },
        el("span", {}, formatDateTime(episode.createdAt)),
        el("span", {}, topicCountLabel(episode.topicCount)),
        episode.durationSeconds ? el("span", {}, formatDuration(episode.durationSeconds)) : null,
        ...episodeBadges(episode).map(badge)),
      el("h2", { class: "detail__title" }, episode.title),
      episode.hook ? el("p", { class: "detail__hook" }, episode.hook) : null,
      el("div", { class: "detail__actions" },
        el("button", { class: "button button--secondary", type: "button", onclick: () => ctx.actions.openFolder(id) }, icon("folder_open"), "Ordner öffnen"),
        el("a", { class: "button button--secondary", href: buildRoute("overview", "run", episode.runId) }, icon("receipt_long"), "Lauf"),
        el("button", { class: "button button--danger", type: "button", onclick: () => ctx.actions.deleteEpisode(id, episode.title) },
          icon("delete"), "Löschen"))),
    episode.isNothing
      ? el("p", { class: "state state--empty" }, icon("bedtime"), "Diesmal gab es nichts Berichtenswertes.")
      : ctx.players.get(episode),
    notes(detail.notes),
    detail.topics.length > 0 ? el("section", { class: "section" }, el("h3", {}, "Themen"), detail.topics.map((t) => topic(t, ctx))) : null,
    script(detail.script));
}

function notes(items) {
  if (!items?.length) return null;
  return el("section", { class: "section notes-box" }, el("h3", {}, icon("info"), " Hinweise zum Lauf"),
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

function topic(t, ctx) {
  const image = safeHttpUrl(t.imageUrl);
  const facts = topicFacts(t);
  const questions = topicQuestions(t);
  const links = topicLinks(t);
  const sources = topicSources(t);
  const suggestion = topicSuggestion(t);
  return el("section", { class: "topic", id: `topic-${t.id}` },
    image ? el("img", { class: "topic__image", src: image, alt: "", loading: "lazy", referrerpolicy: "no-referrer" }) : null,
    el("div", { class: "topic__body" },
      el("div", { class: "badges" }, topicBadges(t).map(badge)),
      el("h3", { class: "topic__title" }, t.title),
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
  return el("details", { class: "section script" },
    el("summary", {}, el("h3", {}, "Skript")),
    el("div", { class: "script__lines" }, lines.map((line) => el("p", { class: `script__line script__line--${line.speaker ?? "closing"}` },
      line.speaker ? el("span", { class: "script__speaker" }, `Sprecher ${line.speaker}`) : null,
      line.text))));
}
