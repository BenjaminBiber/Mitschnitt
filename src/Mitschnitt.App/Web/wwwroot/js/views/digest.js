// Überblick: je Themenkanal die besten Meldungen in Rangfolge, mit Satz, Quellen, Bewertung und Vormerken als Tipp.
// Gelesen wird, was Überblicks- und Podcast-Läufe gesammelt haben; diese Ansicht ruft nichts ab und kein Sprachmodell auf.
import { el, icon, badge, pageBar, emptyState, loadingState, errorState, externalLink, sprite } from "../ui.js";
import { buildRoute } from "../router.js";
import { nextRating, safeHttpUrl } from "../episode-format.js";
import {
  COLLAPSE_FROM, JUMP_FROM, channelCount, channelHint, digestFacts, itemBadges, itemDate, itemSources, refreshButton,
} from "../digest-format.js";

// Auf- und zugeklappte Kanäle; bleibt beim Neuzeichnen erhalten.
const toggled = new Map();

export const digestView = {
  keys: () => ["digest", "digestActivity"],

  enter(ctx) {
    ctx.actions.loadDigest();
  },

  render(state, ctx) {
    const data = state.digest?.data;
    if (!data) {
      if (state.digest?.status === "error") {
        return errorState(`Überblick nicht verfügbar: ${state.digest.error.message}`, { label: "Erneut versuchen", run: ctx.actions.loadDigest });
      }
      return loadingState("Lade Überblick …");
    }

    const button = refreshButton(state.digestActivity);
    const channels = data.channels;
    return el("div", { class: "digest" },
      pageBar("Das Neueste aus deinen Themenkanälen, Wichtiges zuerst. Dafür entsteht keine Folge.", digestFacts(data),
        el("button", {
          class: `button${button.busy ? " is-busy" : ""}`, type: "button", "data-action": "refresh-digest", disabled: button.disabled, title: button.title,
          onclick: () => ctx.actions.startDigest(),
        }, icon("refresh"), sprite("i-reel", "reel"), button.label)),
      channels.length === 0 ? noChannels("Noch kein Themenkanal angelegt.")
        : !channels.some((c) => c.active) ? noChannels("Alle Themenkanäle sind pausiert.")
          : null,
      channels.length >= JUMP_FROM ? jumpList(channels) : null,
      channels.map((channel) => channelSection(channel, channels.length >= COLLAPSE_FROM, ctx)));
  },
};

function noChannels(text) {
  return el("div", { class: "digest__none" }, emptyState(text),
    el("a", { class: "button", href: buildRoute("interests") }, icon("interests"), "Themen öffnen"));
}

const sectionId = (channel) => `digest-channel-${channel.id}`;

/** Sprungliste; Knöpfe statt Anker, weil der Hash der Adresse die Bereiche der App steuert. */
function jumpList(channels) {
  return el("nav", { class: "digest__jump", "aria-label": "Kanäle" }, channels.map((channel) =>
    el("button", {
      class: `digest__jump-item${channel.items.length === 0 ? " digest__jump-item--empty" : ""}`, type: "button", "data-jump": String(channel.id),
      onclick: () => {
        const target = document.getElementById(sectionId(channel));
        if (!target) return;
        target.open = true;
        target.scrollIntoView({ block: "start" });
        target.querySelector("summary")?.focus({ preventScroll: true });
      },
    }, channel.name, channel.items.length > 0 ? el("span", {}, String(channel.items.length)) : null)));
}

function channelSection(channel, collapsed, ctx) {
  const hint = channelHint(channel);
  const open = toggled.get(channel.id) ?? !collapsed;
  return el("details", {
    class: "digest-channel", id: sectionId(channel), "data-channel": String(channel.id), open,
    ontoggle: (event) => toggled.set(channel.id, event.target.open),
  },
  el("summary", { class: "digest-channel__head" },
    el("h2", {}, channel.name),
    el("span", { class: "digest-channel__count" }, hint ? "" : channelCount(channel)),
    channel.active ? null : badge({ label: "Pausiert", kind: "muted" }),
    channel.active && channel.unsupplied ? badge({ label: "Unversorgt", kind: "warn" }) : null,
    sprite("i-arrow-d", "digest-channel__mark")),
  // Ein Kanal ohne eigene Versorgung kann trotzdem noch Meldungen von früher zeigen.
  hint ? el("p", { class: "digest-channel__hint muted" }, hint.text,
    hint.link ? el("a", { href: buildRoute(hint.link === "quellen" ? "sources" : "interests") }, hint.link === "quellen" ? "Quellen öffnen" : "Themen öffnen") : null) : null,
  channel.items.length > 0 ? el("ol", { class: "digest-list" }, channel.items.map((item) => itemRow(item, channel, ctx))) : null);
}

function itemRow(item, channel, ctx) {
  const url = safeHttpUrl(item.url);
  const badges = itemBadges(item);
  const sources = itemSources(item);
  return el("li", { class: "digest-item", "data-item": String(item.candidateId) },
    el("div", { class: "digest-item__body" },
      el("h3", { class: "digest-item__title" }, url ? externalLink(url, item.title) : item.title),
      item.sentence ? el("p", { class: "digest-item__sentence" }, item.sentence) : null,
      el("div", { class: "card__meta" },
        sources.map((source) => externalLink(source.url, source.label)),
        el("span", {}, itemDate(item)),
        item.episodeId ? el("a", { href: buildRoute("episodes", item.episodeId) }, icon("podcasts"), ` In Folge „${item.episodeTitle}“`) : null),
      badges.length > 0 ? el("div", { class: "badges" }, badges.map(badge)) : null,
      ratingReason(item, channel, ctx)),
    el("div", { class: "digest-item__actions" }, ratingButtons(item, channel, ctx), tipButton(item, ctx)));
}

function ratingButtons(item, channel, ctx) {
  const button = (value, glyph, label) => el("button", {
    class: `rating__button${item.rating === value ? " rating__button--active" : ""}`, type: "button",
    "aria-pressed": String(item.rating === value), "aria-label": label, title: label,
    onclick: () => ctx.actions.rateItem(item.candidateId, channel.id, nextRating(item.rating, value)),
  }, icon(glyph));
  return el("div", { class: "rating", role: "group", "aria-label": "Meldung bewerten" },
    button("UP", "thumb_up", "Gefällt mir – mehr davon"),
    button("DOWN", "thumb_down", "Gefällt mir nicht – weniger davon"));
}

function tipButton(item, ctx) {
  const label = item.tipped ? "Als Tipp für die nächste Folge vorgemerkt" : "Als Tipp für die nächste Folge vormerken";
  return el("button", {
    class: "button button--icon digest-item__tip", type: "button", "data-action": "tip-item", disabled: item.tipped, "aria-label": label, title: label,
    onclick: () => ctx.actions.tipItem(item.candidateId),
  }, icon(item.tipped ? "bookmark_added" : "bookmark_add"));
}

// Grund zum Daumen runter, freiwillig, wie an den Themen einer Folge.
function ratingReason(item, channel, ctx) {
  if (item.rating !== "DOWN") return null;
  const id = `digest-reason-${channel.id}-${item.candidateId}`;
  const input = el("input", { class: "input", id, type: "text", maxlength: "300", value: item.ratingReason ?? "", placeholder: "z. B. nur Werbung" });
  return el("form", {
    class: "field rating-reason",
    onsubmit: (event) => {
      event.preventDefault();
      ctx.actions.rateItem(item.candidateId, channel.id, "DOWN", input.value.trim() || null);
    },
  },
  el("label", { class: "field__label", for: id }, "Was hat nicht gepasst? (freiwillig)"),
  el("div", { class: "field__row" }, input,
    el("button", { class: "button button--secondary", type: "submit" }, item.ratingReason ? "Grund ändern" : "Grund speichern")));
}
