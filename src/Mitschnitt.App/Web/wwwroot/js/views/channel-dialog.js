// Dialog „Kanal anlegen“ (frei oder aus einer Vorlage) und „Kanal bearbeiten“ mit Blickwinkel, eigenen Schwellen und Suchauftrag.
import { el } from "../ui.js";
import { dialogField, openDialog } from "../dialog.js";
import { checkBox } from "../controls.js";
import { CHANNEL_LIMITS, limitValue } from "../interest-format.js";

const NAME_MAX = 60;
const PERSPECTIVE_MAX = 600;

/** Öffnet den Dialog; channel null legt an. Die Vorlagen kommen erst beim Anlegen von der App. */
export async function openChannelDialog(ctx, channel) {
  let templates = [];
  if (!channel) {
    try {
      templates = await ctx.actions.fetchChannelTemplates();
    } catch (error) {
      ctx.actions.notify?.("error", `Vorlagen nicht geladen: ${error.message}`);
      return null;
    }
  }

  const name = el("input", { id: "channel-name", class: "field__input", type: "text", maxlength: NAME_MAX, value: channel?.name ?? "", autocomplete: "off",
    placeholder: "z. B. Heimautomatisierung" });
  const perspective = el("textarea", { id: "channel-perspective", class: "field__input", rows: 4, maxlength: PERSPECTIVE_MAX,
    placeholder: "Für wen ist das, was zählt, was nicht? Ein bis zwei Sätze reichen." }, channel?.perspective ?? "");
  const template = el("select", { id: "channel-template", class: "field__input", name: "template" },
    el("option", { value: "" }, "Ohne Vorlage"),
    templates.map((entry) => el("option", { value: entry.key }, entry.exists ? `${entry.name} (schon angelegt)` : entry.name)));
  const limits = channel
    ? CHANNEL_LIMITS.map((limit) => ({
      ...limit,
      input: el("input", { id: `channel-${limit.key}`, class: "field__input", type: "number", min: limit.min, max: limit.max, step: 1,
        value: channel[limit.key] ?? "", placeholder: "wie allgemein" }),
    }))
    : [];
  let searchEnabled = channel?.searchEnabled === true;

  return openDialog({
    title: channel ? `Kanal „${channel.name}“ bearbeiten` : "Kanal anlegen",
    intro: channel ? null : "Aus einer Vorlage übernimmt die App Blickwinkel und Themen; beides kannst du danach ändern. Eigene Angaben hier gehen vor.",
    body: [
      channel ? null : dialogField("channel-template", "Vorlage", template),
      dialogField("channel-name", channel ? "Name" : "Name (bei einer Vorlage optional)", name),
      dialogField("channel-perspective", "Blickwinkel", perspective, "Gilt als Maßstab beim Bewerten und beim Schreiben der Folge."),
      channel ? el("div", { class: "channel-limits" }, limits.map((limit) => dialogField(limit.input.getAttribute("id"), limit.label, limit.input))) : null,
      channel ? checkBox({
        id: "channel-search", checked: searchEnabled, label: "Suchauftrag",
        hint: "Sucht bei jedem Podcast-Lauf im Netz nach Meldungen zu diesem Kanal. Zählt zum Verbrauch deines Claude-Abos.",
        onChange: (on) => { searchEnabled = on; },
      }) : null,
    ],
    submitIcon: "check", submitLabel: channel ? "Speichern" : "Anlegen", focus: name,
    returnFocus: channel ? `[data-channel-edit="${channel.id}"]` : "[data-action=channel-add]",
    onSubmit: () => {
      const chosenName = String(name.value ?? "").trim(), templateKey = template.value || null;
      if (chosenName === "" && !templateKey) return "Bitte einen Namen angeben.";
      const text = String(perspective.value ?? "").trim() || null;
      if (!channel) return ctx.actions.addChannel({ name: chosenName, perspective: text, templateKey });
      return ctx.actions.saveChannel({
        id: channel.id, name: chosenName, perspective: text, searchEnabled,
        ...Object.fromEntries(limits.map((limit) => [limit.key, limitValue(limit.input.value)])),
      });
    },
  });
}
