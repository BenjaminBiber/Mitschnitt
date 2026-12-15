// Zuordnung von Quellen zu Themenkanälen: Auswahlfeld für Dialoge, Dialog je Quelle und Dialog je Kanal.
import { el } from "../ui.js";
import { checkBox } from "../controls.js";
import { openDialog } from "../dialog.js";
import { assignmentHint, sourceChannelLabel, toggleId } from "../coverage-format.js";
import { groupSources, sourceName } from "../source-format.js";

/** Auswahl „Für welche Kanäle“: { node, value() }; nichts angehakt heißt für alle. Ohne Kanäle fehlt der Knoten. */
export function channelPicker(channels, selected = [], idPrefix = "pick-channel") {
  const all = channels.map((c) => c.id);
  let picked = all.filter((id) => selected.includes(id));
  const state = el("p", { class: "field__hint", "data-role": "channel-state" });
  const refresh = () => { state.textContent = picked.length === 0 ? "Nichts angehakt: Die Quelle gilt für alle Kanäle." : "Die Quelle liefert nur für die angehakten Kanäle."; };
  refresh();
  return {
    value: () => picked,
    node: channels.length === 0 ? null : el("fieldset", { class: "field channel-picker" },
      el("legend", { class: "field__label" }, "Für welche Kanäle?"),
      el("div", { class: "channel-picker__list" }, channels.map((channel) => checkBox({
        id: `${idPrefix}-${channel.id}`, label: channel.name, checked: picked.includes(channel.id),
        onChange: (on) => { picked = toggleId(picked, channel.id, on, all); refresh(); },
      }))),
      state),
  };
}

/** Dialog „Kanäle für <Quelle>“. */
export function openSourceChannelsDialog(ctx, source, channels) {
  const picker = channelPicker(channels, source.channelIds ?? []);
  return openDialog({
    title: `Kanäle für „${sourceName(source)}“`,
    intro: "Meldungen einer zugeordneten Quelle zählen nur in ihren Kanälen. Es gilt ab dem nächsten Lauf; schon Eingeordnetes bleibt.",
    body: picker.node,
    submitIcon: "check", submitLabel: "Übernehmen", returnFocus: `[data-source-channels="${source.id}"]`,
    onSubmit: () => ctx.actions.setSourceChannels(source.id, picker.value()),
  });
}

/** Dialog „Quellen für <Kanal>“: alle Quellen zum Anhaken; holt sie selbst, wenn die Ansicht sie nicht hat. */
export async function openChannelSourcesDialog(ctx, channel, returnFocus) {
  let sources;
  try {
    sources = await ctx.actions.fetchSources();
  } catch (error) {
    ctx.actions.notify?.("error", `Quellen nicht geladen: ${error.message}`);
    return null;
  }

  const all = sources.map((s) => s.id);
  let picked = sources.filter((s) => (s.channelIds ?? []).includes(channel.id)).map((s) => s.id);
  const names = await ctx.actions.fetchChannelNames();
  const hint = el("p", { class: "field__hint", role: "status" });
  const refresh = () => { hint.textContent = assignmentHint(channel, sources, picked) ?? ""; };
  return openDialog({
    title: `Quellen für „${channel.name}“`,
    intro: "Angehakte Quellen sind diesem Kanal zugeordnet. Quellen für alle Kanäle liefern auch ohne Haken.",
    body: sources.length === 0
      ? el("p", { class: "muted" }, "Noch keine Quelle eingetragen. Lege unter „Quellen“ welche an.")
      : [el("div", { class: "suggestions" }, groupSources(sources).map((group) => el("div", { class: "suggestions__group" },
        el("h3", { class: "suggestions__title" }, group.label),
        group.items.map((source) => checkBox({
          id: `pick-source-${source.id}`, label: sourceName(source), hint: sourceChannelLabel(source, names), checked: picked.includes(source.id),
          onChange: (on) => { picked = toggleId(picked, source.id, on, all); refresh(); },
        }))))), hint],
    submitIcon: "check", submitLabel: "Übernehmen", returnFocus,
    onSubmit: () => ctx.actions.setChannelSources(channel, picked),
  });
}
