// Dialog „Von Claude vorschlagen lassen“: erst Thema oder Selbstbeschreibung (oder ein Kanal bzw. ein eigenes Thema aus der Themenliste),
// dann die von Claude gefundenen und von der App geprüften Quellen zum Anhaken. Angelegt wird nur, was angehakt ist.
import { el } from "../ui.js";
import { KEEP_OPEN, dialogField, openDialog } from "../dialog.js";
import { addManyPayload, initialPicks, suggestionSummary, togglePick } from "../suggestion-format.js";
import { suggestionList } from "./suggestion-list.js";

/** Höchstlänge wie SourceSuggestionService.MaxTopicLength. */
export const TOPIC_MAX = 300;

/**
 * Öffnet den Dialog. Mit interest (eigenes Thema) oder channel (Kanal), je { id, name }, entfällt das Eingabefeld.
 * returnFocus ist der Selektor des auslösenden Knopfs.
 */
export function openClaudeSuggestDialog(ctx, { interest = null, channel = null, returnFocus = null } = {}) {
  const given = channel ?? interest;
  const topic = el("textarea", { id: "claude-topic", class: "field__input", rows: 2, maxlength: String(TOPIC_MAX),
    placeholder: "z. B. Milchviehbetrieb mit Biogas in Niedersachsen" });
  const stage = el("div", { class: "claude-suggest", "data-role": "claude-stage" },
    given
      ? el("p", {}, `${channel ? "Kanal" : "Thema"}: „${given.name}“`)
      : dialogField("claude-topic", "Thema oder kurze Selbstbeschreibung", topic, "Claude sucht dazu im Netz passende Feeds, Seiten, Subreddits und Kanäle."));
  let items = null;
  let picks = [];

  const showResults = (found) => {
    items = found;
    picks = initialPicks(found);
    const count = el("p", { class: "muted", "data-role": "suggestion-count" });
    const refresh = () => { count.textContent = `${suggestionSummary(found)} · ${picks.length} angehakt`; };
    refresh();
    stage.replaceChildren(...(found.length === 0
      ? [el("p", { class: "muted" }, "Claude hat keine neuen Quellen gefunden, die es nicht schon gibt.")]
      : [count, suggestionList(found, picks, (key, on) => { picks = togglePick(picks, key, on); refresh(); }, "claude-suggestion")]));
    const submit = dialog?.form?.querySelector?.("button[type=submit]");
    if (submit) submit.textContent = found.length === 0 ? "Schließen" : "Auswahl übernehmen";
  };

  const dialog = openDialog({
    title: "Von Claude vorschlagen lassen",
    intro: "Claude sucht mit Websuche nach passenden Quellen. Die App prüft danach jede Adresse; nicht erreichbare sind nicht vorgewählt. Nichts wird angelegt, bevor du es übernimmst. Der Aufruf zählt zum Verbrauch deines Claude-Abos.",
    body: stage,
    submitIcon: "auto_awesome", submitLabel: "Vorschläge suchen", focus: given ? null : topic,
    returnFocus,
    onSubmit: async () => {
      if (items) return picks.length === 0 ? null : ctx.actions.adoptSources(addManyPayload(items, picks));
      const text = (topic.value ?? "").trim();
      if (!given && text.length === 0) return "Bitte ein Thema oder eine kurze Beschreibung eintragen.";
      const waiting = el("p", { class: "muted", role: "status" }, "Claude sucht und die App prüft die Adressen – das kann einige Minuten dauern …");
      const before = [...stage.childNodes ?? stage.children ?? []];
      stage.replaceChildren(...before, waiting);
      try {
        showResults(await ctx.actions.suggestWithClaude(channel ? { channelId: channel.id } : interest ? { interestId: interest.id } : { topic: text }));
        return KEEP_OPEN;
      } catch (error) {
        stage.replaceChildren(...before);
        return error.message;
      }
    },
  });
  return dialog;
}
