// Einstellungen › Über & Updates: installierte Version, nach Updates suchen, gefundenes Update installieren.
import { el, icon, badge, loadingState, errorState, externalLink } from "../ui.js";
import { describeUpdate, releaseNoteLines } from "../update-format.js";

const REPOSITORY_URL = "https://github.com/BenjaminBiber/Mitschnitt";

/** Inhalt des Reiters; state.update ist der geladene Zustand von `update.get`. */
export function renderAbout(state, ctx) {
  const update = state.update;
  if (!update?.data) {
    if (update?.status === "error") {
      return errorState(`Update-Stand nicht verfügbar: ${update.error.message}`, { label: "Erneut versuchen", run: ctx.actions.loadUpdate });
    }
    return loadingState("Lade Update-Stand …");
  }

  const data = update.data;
  const summary = describeUpdate(data);
  const notes = releaseNoteLines(data.notes);
  return el("div", { class: "about" },
    el("section", { class: "section" },
      el("h3", {}, icon("info"), "Mitschnitt"),
      el("p", {}, "Version ", el("strong", { id: "about-version" }, data.currentVersion)),
      el("p", { class: "muted" }, "Private KI-Neuigkeiten als Podcast. Quelltext und Releases: ", externalLink(REPOSITORY_URL, "github.com/BenjaminBiber/Mitschnitt"), ".")),
    el("section", { class: "section", "aria-live": "polite" },
      el("h3", {}, icon("system_update"), "Updates"),
      el("p", {}, badge({ label: summary.title, kind: summary.kind })),
      summary.detail ? el("p", { class: "muted" }, summary.detail) : null,
      summary.progress === null ? null : el("progress", { class: "about__progress", max: 100, value: summary.progress, "aria-label": "Download-Fortschritt" }),
      notes.length > 0 && summary.canInstall
        ? el("div", { class: "about__notes" }, el("h4", {}, "Neu in ", data.availableVersion), el("ul", {}, notes.map((line) => el("li", {}, line))))
        : null,
      el("div", { class: "detail__actions" },
        el("button", { class: "button", type: "button", id: "update-check", disabled: !summary.canCheck, onclick: ctx.actions.checkUpdate },
          icon("refresh"), "Nach Updates suchen"),
        summary.canInstall
          ? el("button", { class: "button", type: "button", id: "update-install", onclick: ctx.actions.installUpdate },
            icon("download"), `Version ${data.availableVersion} installieren und neu starten`)
          : null)));
}
