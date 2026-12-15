// Quellen unter #/sources: je Typ ein Abschnitt (untereinander) unter einem Trennstrich mit Anbieter-Zeichen, darin die Quellen als
// Kacheln (an/aus, sperren, löschen, letzter Abruf, Abrufweg, Fehler). Hinzufügen im Dialog mit Prüfung je Typ; Vorschläge zu den
// gewählten Themen (Themenkatalog) im Dialog „Vorschläge für deine Themen“ zum Anhaken; weitere schlägt Claude vor
// (views/claude-suggest.js); bezahlte Newsletter als privater Feed.
// Darüber die Abdeckung: je Themenkanal, welche Quellen ihn speisen und wie viel davon zählt, mit Zuordnung.
// Darunter die Sperrliste (spec.md › FR-059): ansehen, hinzufügen, aufheben.
import { el, icon, badge, sprite, pageBar, emptyState, loadingState, errorState } from "../ui.js";
import { switchControl } from "../controls.js";
import { dialogField, openDialog } from "../dialog.js";
import { formatShortDateTime } from "../format.js";
import {
  MAX_PRIVATE_URL, SOURCE_TYPES, fetchPathLabel, groupSources, privateFeedLabel, sourceMark, sourceName, typeInfo, validatePrivateFeed, validateSource,
} from "../source-format.js";
import { addManyPayload, initialPicks, suggestionKey, suggestionSummary, togglePick } from "../suggestion-format.js";
import { suggestionList } from "./suggestion-list.js";
import { BLOCK_KINDS, blockKindInfo, blockLabel, sourceBlockable, validateBlock } from "../blocklist-format.js";
import { openClaudeSuggestDialog } from "./claude-suggest.js";
import { coverageFlags, coverageProblems, coverageSummary, lastSuccessText, sourceChannelLabel } from "../coverage-format.js";
import { channelPicker, openChannelSourcesDialog, openSourceChannelsDialog } from "./source-channels.js";

// Aufgeklappte Kanäle der Abdeckung; bleibt beim Neuzeichnen erhalten.
const openCoverage = new Set();

export const sourcesView = {
  /** Zustandsteile, deren Änderung die Ansicht neu zeichnet. */
  keys: () => ["sources", "blocks", "coverage"],

  enter(ctx) {
    ctx.actions.loadSources();
    ctx.actions.loadBlocks?.();
    ctx.actions.loadCoverage?.();
  },

  render(state, ctx) {
    const loadable = state.sources;
    const items = loadable?.data?.items;
    if (!items) {
      if (loadable?.status === "error") {
        return errorState(`Quellen nicht verfügbar: ${loadable.error.message}`, { label: "Erneut versuchen", run: ctx.actions.loadSources });
      }
      return loadingState("Lade Quellen …");
    }

    const groups = groupSources(items);
    const channels = state.coverage?.data?.channels ?? [];
    const open = () => openSourceDialog(ctx, channels);
    const suggest = () => openSuggestionDialog(ctx);
    const paid = () => openPrivateFeedDialog(ctx, null, channels);
    const claude = () => openClaudeSuggestDialog(ctx, { returnFocus: "[data-action=source-claude]" });
    const on = items.filter((source) => source.enabled).length;
    const failed = items.filter((source) => source.enabled && source.lastError).length;
    return el("div", { class: "source-view" },
      pageBar("Aus diesen Quellen sammelt jeder Lauf. Ausgeschaltete Quellen bleiben in der Liste und werden übersprungen.",
        [`${items.length} ${items.length === 1 ? "Quelle" : "Quellen"}`, `${on} an`, failed > 0 ? `${failed} mit Fehler` : "ohne Fehler"],
        el("div", { class: "source-view__actions" },
          el("button", { class: "button button--secondary", type: "button", "data-action": "source-suggest", onclick: suggest }, icon("playlist_add"), "Vorschläge für meine Themen"),
          el("button", { class: "button button--secondary", type: "button", "data-action": "source-claude", onclick: claude }, icon("auto_awesome"), "Von Claude vorschlagen lassen"),
          el("button", { class: "button button--secondary", type: "button", "data-action": "source-private", onclick: paid }, icon("lock"), "Privater Feed"),
          el("button", { class: "button", type: "button", "data-action": "source-add", onclick: open }, icon("add"), "Quelle hinzufügen"))),
      coverageSection(state.coverage, ctx),
      groups.length === 0
        ? emptyState("Noch keine Quelle eingetragen. Passende Quellen zu deinen Themen findest du unter „Vorschläge für meine Themen“.", { label: "Vorschläge ansehen", run: suggest })
        : el("div", { class: "source-groups" }, groups.map((group) => groupSection(group, ctx, channels))),
      blockSection(state.blocks, ctx));
  },
};

// Abdeckung der letzten Tage: je Kanal eine Zeile mit Summe und Auffälligkeiten, aufgeklappt die Quellen als Tabelle.
function coverageSection(loadable, ctx) {
  const data = loadable?.data;
  if (!data) {
    return loadable?.status === "error" ? el("p", { class: "form-error" }, `Abdeckung nicht verfügbar: ${loadable.error.message}`) : null;
  }
  return el("section", { class: "source-group", "data-section": "coverage" },
    el("h2", { class: "source-group__rule" }, icon("radar"), el("span", {}, "Abdeckung"), el("span", { class: "source-group__count" }, `${data.days} Tage`)),
    data.channels.length === 0
      ? el("p", { class: "muted" }, "Noch kein Themenkanal angelegt.")
      : el("div", { class: "coverage" }, data.channels.map((channel) => coverageChannel(channel, ctx))));
}

function coverageChannel(channel, ctx) {
  const problems = coverageProblems(channel);
  const assign = `[data-coverage-assign="${channel.id}"]`;
  return el("details", {
    class: "coverage__channel", "data-coverage": channel.id, open: openCoverage.has(channel.id),
    ontoggle: (event) => (event.target.open ? openCoverage.add(channel.id) : openCoverage.delete(channel.id)),
  },
  el("summary", { class: "coverage__head" },
    el("strong", {}, channel.name),
    el("span", { class: "muted" }, coverageSummary(channel)),
    el("span", { class: "badges" },
      channel.unsupplied ? badge({ label: "Unversorgt", kind: "warn" }) : null,
      channel.active ? null : badge({ label: "Pausiert", kind: "muted" }),
      problems > 0 ? badge({ label: problems === 1 ? "1 auffällige Quelle" : `${problems} auffällige Quellen`, kind: "warn" }) : null),
    sprite("i-arrow-d", "coverage__mark")),
  el("div", { class: "coverage__body" },
    channel.unsupplied
      ? el("p", { class: "muted" }, "Für diesen Kanal liefert nichts. Lass dir Quellen vorschlagen, ordne welche zu oder schalte unter „Themen“ seinen Suchauftrag ein.") : null,
    channel.rows.length > 0 ? el("table", { class: "table coverage__table" },
      el("thead", {}, el("tr", {}, el("th", {}, "Quelle"), el("th", {}, "Geliefert"), el("th", {}, "Über der Schwelle"), el("th", {}, "Letzter Erfolg"), el("th", {}, "Zustand"))),
      el("tbody", {}, channel.rows.map(coverageRow))) : null,
    el("div", { class: "source-view__actions" },
      el("button", {
        class: "button button--secondary", type: "button", "data-coverage-assign": channel.id, onclick: () => openChannelSourcesDialog(ctx, channel, assign),
      }, icon("link"), "Quellen zuordnen"),
      el("button", {
        class: "button button--secondary", type: "button", "data-coverage-suggest": channel.id,
        onclick: () => openSuggestionDialog(ctx, channel, `[data-coverage-suggest="${channel.id}"]`),
      }, icon("playlist_add"), "Vorschläge ansehen"))));
}

function coverageRow(row) {
  const mark = row.type ? sourceMark(row.type) : null;
  const flags = coverageFlags(row);
  return el("tr", {},
    el("td", {}, el("span", { class: "step-source", title: row.type ? typeInfo(row.type).label : "Websuche im Podcast-Lauf" },
      mark ? sprite(mark) : icon(row.type ? "rss_feed" : "travel_explore"), row.name),
    row.forAll ? el("small", { class: "coverage__for-all" }, "für alle Kanäle") : null),
    el("td", {}, String(row.delivered)), el("td", {}, String(row.aboveThreshold)),
    el("td", {}, lastSuccessText(row)),
    el("td", {}, flags.length > 0
      ? el("span", { class: "badges" }, flags.map((flag) => el("span", { class: `badge badge--${flag.kind}`, title: flag.hint }, flag.label))) : "–"));
}

// Sperrliste unter den Quellen: Trennstrich wie bei den Typen, darunter je Sperre eine Zeile mit „Aufheben“.
function blockSection(loadable, ctx) {
  const items = loadable?.data?.items;
  const open = () => openBlockDialog(ctx);
  const body = items
    ? items.length === 0
      ? el("p", { class: "muted source-blocks__empty" }, "Nichts gesperrt. Gesperrte Domains und Konten tauchen in keinem Lauf mehr auf.")
      : el("ul", { class: "source-blocks" }, items.map((block) => blockRow(block, ctx)))
    : loadable?.status === "error"
      ? el("p", { class: "form-error" }, `Sperrliste nicht verfügbar: ${loadable.error.message}`)
      : el("p", { class: "muted" }, "Lade Sperrliste …");
  return el("section", { class: "source-group source-group--blocks", "data-section": "blocks" },
    el("h2", { class: "source-group__rule" },
      icon("block"),
      el("span", {}, "Gesperrt"),
      el("span", { class: "source-group__count" }, items ? String(items.length) : "")),
    el("p", { class: "muted" }, "Gesperrtes wird nicht gesammelt, nicht als Beleg genannt und nicht vorgeschlagen. Eine Domain sperrt auch ihre Unterdomains."),
    body,
    el("button", { class: "button button--secondary", type: "button", "data-action": "block-add", onclick: open }, icon("block"), "Sperre hinzufügen"));
}

function blockRow(block, ctx) {
  const label = blockLabel(block);
  return el("li", { class: "source-blocks__item", "data-id": block.id },
    el("span", { class: "source-blocks__kind" }, blockKindInfo(block.kind).label),
    el("strong", {}, label),
    el("button", {
      class: "button button--secondary source-blocks__remove", type: "button", "data-action": "unblock", "aria-label": `Sperre für ${label} aufheben`,
      onclick: () => ctx.actions.removeBlock(block.id, label),
    }, icon("undo"), "Aufheben"));
}

/** Dialog „Sperre hinzufügen“: Art und Wert; der Wert darf auch eine Adresse sein. */
function openBlockDialog(ctx) {
  const first = BLOCK_KINDS[0];
  const kind = el("select", { id: "block-kind", class: "field__input", name: "kind" }, BLOCK_KINDS.map((k) => el("option", { value: k.kind }, k.label)));
  const valueLabel = el("span", { class: "field__label" }, first.field);
  const value = el("input", { id: "block-value", class: "field__input", name: "value", type: "text", placeholder: first.placeholder, autocomplete: "off" });
  const hint = el("span", { class: "field__hint" }, first.hint);

  kind.addEventListener("change", () => {
    const info = blockKindInfo(kind.value);
    valueLabel.textContent = info.field;
    value.setAttribute("placeholder", info.placeholder);
    hint.textContent = info.hint;
  });

  return openDialog({
    title: "Sperre hinzufügen",
    intro: "Gesperrtes taucht in keinem Lauf mehr auf: nicht als Kandidat, nicht als Beleg und nicht in Quellen-Paketen.",
    body: [
      dialogField("block-kind", "Art", kind),
      el("label", { class: "field", for: "block-value" }, valueLabel, value, hint),
    ],
    submitIcon: "block", submitLabel: "Sperren", focus: kind, returnFocus: "[data-action=block-add]",
    onSubmit: () => {
      const chosen = kind.value ?? first.kind, text = value.value ?? "";
      return validateBlock(chosen, text) ?? ctx.actions.addBlock({ kind: chosen, value: text.trim() });
    },
  });
}

// Abschnitt je Typ: Trennstrich mit Zeichen, Name und Zählung, darunter die Kacheln. Die Abschnitte stehen untereinander.
function groupSection(group, ctx, channels) {
  const mark = sourceMark(group.type);
  const on = group.items.filter((source) => source.enabled).length;
  return el("section", { class: "source-group", "data-type": group.type },
    el("h2", { class: "source-group__rule" },
      mark ? sprite(mark, "source-group__mark") : null,
      el("span", {}, group.label),
      el("span", { class: "source-group__count" }, group.items.length === on ? `${on}` : `${on} von ${group.items.length} an`)),
    el("ul", { class: "source-tiles" }, group.items.map((source) => tile(source, ctx, channels))));
}

// Kachel mit fester Form, damit alle gleich hoch sind: Kopf mit Schalter, Name und Löschen; unter dem Namen eine
// Zeile, die den letzten Fehler zeigt oder sonst den Wert hinter dem Anzeigenamen (oder leer bleibt); darunter eine
// Zeile mit letztem Abruf, Abrufweg und Showcase. Jede Zeile ist einzeilig, der volle Text steht im Tooltip.
// Mit Themenkanälen kommt eine Zeile dazu, die zeigt und ändert, für welche die Quelle gilt.
// Aus = gestrichelt, Fehler = orangener Rand links.
function tile(source, ctx, channels) {
  const name = sourceName(source);
  const error = source.enabled && source.lastError ? source.lastError : null;
  const sub = error ?? (source.isPrivate ? privateFeedLabel(source) : source.label ? source.value : "");
  const route = fetchPathLabel(source);
  return el("li", { class: `source-tile${source.enabled ? "" : " is-off"}${error ? " has-error" : ""}${source.blocked ? " is-blocked" : ""}`, "data-id": source.id },
    el("div", { class: "source-tile__head" },
      switchControl({ id: `source-on-${source.id}`, checked: source.enabled, label: `${name} abrufen`,
        onChange: (on) => ctx.actions.toggleSource(source.id, on) }),
      el("div", { class: "source-tile__name" },
        el("strong", { title: source.label && !source.isPrivate ? `${name} · ${source.value}` : name }, name),
        el("span", { class: `source-tile__sub${error ? " is-error" : ""}`, title: sub || null, role: error ? "note" : null },
          error ? icon("error_outline") : source.isPrivate ? icon("lock") : null, sub)),
      source.isPrivate ? el("button", {
        class: "button button--icon source-tile__key", type: "button", "data-action": "private-replace", "aria-label": `Adresse von ${name} ersetzen`, title: "Adresse ersetzen",
        onclick: () => openPrivateFeedDialog(ctx, source),
      }, icon("key")) : null,
      !source.isPrivate && sourceBlockable(source) ? el("button", {
        class: "button button--secondary button--icon source-tile__block", type: "button", "data-action": "block", "aria-label": `${name} sperren`, title: "Sperren",
        onclick: () => ctx.actions.blockSource(source.id, name),
      }, icon("block")) : null,
      el("button", {
        class: "button button--danger button--icon source-tile__delete", type: "button", "data-action": "delete", "aria-label": `${name} löschen`, title: "Löschen",
        onclick: () => ctx.actions.deleteSource(source.id, name),
      }, icon("delete"))),
    el("p", { class: "source-tile__meta" },
      el("span", { title: "Letzter Abruf" }, icon("schedule"), source.lastFetchedAt ? formatShortDateTime(source.lastFetchedAt) : "Noch nie abgerufen"),
      el("span", { class: "source-tile__route", title: `Abrufweg: ${route}` }, icon("route"), el("span", {}, route)),
      source.isShowcaseSource ? badge({ label: "Showcase", kind: "accent" }) : null,
      source.blocked ? badge({ label: "gesperrt", kind: "warn" }) : null),
    channels.length > 0 ? el("button", {
      class: "source-tile__channels", type: "button", "data-source-channels": source.id, title: `Gilt für: ${sourceChannelLabel(source, channels)}. Zum Ändern anklicken.`,
      onclick: () => openSourceChannelsDialog(ctx, source, channels),
    }, icon("interests"), el("span", {}, sourceChannelLabel(source, channels))) : null);
}

/** Dialog „Quelle hinzufügen“: Beschriftung und Beispiel des Wertfelds folgen dem Typ. */
function openSourceDialog(ctx, channels) {
  const picker = channelPicker(channels);
  const first = SOURCE_TYPES[0];
  const type = el("select", { id: "source-type", class: "field__input", name: "type" }, SOURCE_TYPES.map((t) => el("option", { value: t.type }, t.label)));
  const valueLabel = el("span", { class: "field__label" }, first.field);
  const value = el("input", { id: "source-value", class: "field__input", name: "value", type: "text", placeholder: first.placeholder, autocomplete: "off" });
  const label = el("input", { id: "source-label", class: "field__input", name: "label", type: "text", autocomplete: "off" });

  type.addEventListener("change", () => {
    const info = typeInfo(type.value);
    valueLabel.textContent = info.field;
    value.setAttribute("placeholder", info.placeholder);
  });

  return openDialog({
    title: "Quelle hinzufügen",
    intro: "Der Wert wird je Typ geprüft. Die neue Quelle ist sofort an und wird beim nächsten Lauf abgerufen.",
    body: [
      dialogField("source-type", "Typ", type),
      el("label", { class: "field", for: "source-value" }, valueLabel, value),
      dialogField("source-label", "Anzeigename (optional)", label),
      picker.node,
    ],
    submitIcon: "add", submitLabel: "Hinzufügen", focus: type, returnFocus: "[data-action=source-add]",
    onSubmit: () => {
      const chosen = type.value ?? first.type, text = value.value ?? "";
      return validateSource(chosen, text) ?? ctx.actions.addSource({
        type: chosen, value: text.trim(), label: (label.value ?? "").trim() || null, ...(picker.value().length > 0 ? { channelIds: picker.value() } : {}),
      });
    },
  });
}

/**
 * Dialog „Vorschläge für deine Themen“: Quellen aus dem Themenkatalog zu den gewählten Themen zum Anhaken. Vorgewählt sind
 * alle fehlenden außer kostenpflichtigen; „Auswahl übernehmen“ trägt die angehakten ein. Mit channel nur zu diesem Kanal.
 */
export async function openSuggestionDialog(ctx, channel = null, returnFocus = "[data-action=source-suggest]") {
  let items;
  try {
    items = await ctx.actions.fetchSuggestions(channel?.id);
  } catch (error) {
    ctx.actions.notify?.("error", `Vorschläge nicht geladen: ${error.message}`);
    return null;
  }
  let picks = initialPicks(items);
  const count = el("p", { class: "muted", "data-role": "suggestion-count" });
  const refresh = () => { count.textContent = `${suggestionSummary(items)} · ${picks.length} angehakt`; };
  refresh();
  const missing = items.filter((item) => !item.exists);
  const body = items.length === 0
    ? el("p", { class: "muted" }, channel
      ? "Zu diesem Kanal kennt der Katalog keine Quellen. Wähle unter „Themen“ Kacheln aus einer Vorlage, lass Claude dort Quellen suchen oder trage eine selbst ein."
      : "Zu deinen gewählten Themen kennt der Katalog keine Quellen. Wähle unter „Themen“ weitere Kacheln oder trage eine Quelle selbst ein.")
    : [count, suggestionList(items, picks, (key, on) => { picks = togglePick(picks, key, on); refresh(); }, "dialog-suggestion")];
  return openDialog({
    title: channel ? `Vorschläge für „${channel.name}“` : "Vorschläge für deine Themen",
    intro: "Quellen aus dem Themenkatalog zu deinen gewählten Themen. Schon eingetragene sind markiert; „ungeprüft“ heißt, die Adresse wurde vor der Aufnahme in den Katalog nicht abgerufen.",
    body,
    submitIcon: "playlist_add", submitLabel: missing.length === 0 ? "Schließen" : "Auswahl übernehmen",
    returnFocus,
    onSubmit: () => {
      const payload = addManyPayload(items, picks.filter((key) => missing.some((item) => suggestionKey(item) === key)));
      return payload.items.length === 0 ? null : ctx.actions.adoptSources(payload);
    },
  });
}

/**
 * Dialog „Privater Feed“ für bezahlte Newsletter: persönliche Feed-Adresse und Anzeigename. Mit source ersetzt er nur
 * die Adresse. Die Adresse geht einmal zum Host, wird dort verschlüsselt abgelegt und nie wieder angezeigt.
 */
export function openPrivateFeedDialog(ctx, source, channels = []) {
  const picker = channelPicker(source ? [] : channels);
  const replacing = Boolean(source);
  const url = el("input", { id: "private-url", class: "field__input", name: "url", type: "url", autocomplete: "off", spellcheck: "false",
    maxlength: String(MAX_PRIVATE_URL), placeholder: "https://…/feed?token=…" });
  const label = el("input", { id: "private-label", class: "field__input", name: "label", type: "text", autocomplete: "off" });
  return openDialog({
    title: replacing ? `Adresse von „${source.label ?? "Privater Feed"}“ ersetzen` : "Privater Feed",
    intro: "Viele Newsletter-Dienste (z. B. Substack, Ghost, Steady) geben zahlenden Abonnenten eine persönliche Feed-Adresse. Sie enthält einen geheimen Schlüssel: Mitschnitt prüft den Feed einmal, legt die Adresse verschlüsselt ab und zeigt sie nie wieder an. Die Inhalte bleiben auf diesem Rechner und dienen nur deiner privaten Folge.",
    body: [
      dialogField("private-url", "Persönliche Feed-Adresse", url, "Steht meist in den Konto- oder Abo-Einstellungen des Newsletters („RSS“, „Podcast-/Feed-Link“)."),
      replacing ? null : dialogField("private-label", "Anzeigename", label, "Zum Beispiel der Name des Newsletters."),
      picker.node,
    ],
    submitIcon: replacing ? "key" : "add", submitLabel: replacing ? "Ersetzen" : "Prüfen und hinzufügen", focus: url,
    returnFocus: replacing ? `[data-id="${source.id}"] [data-action=private-replace]` : "[data-action=source-private]",
    onSubmit: () => {
      const text = (url.value ?? "").trim(), name = (label.value ?? "").trim();
      const invalid = validatePrivateFeed(text, name, { requireLabel: !replacing });
      if (invalid) return invalid;
      return replacing ? ctx.actions.replacePrivateFeed(source.id, text) : ctx.actions.addPrivateFeed({
        url: text, label: name, ...(picker.value().length > 0 ? { channelIds: picker.value() } : {}),
      });
    },
  });
}
