// Projekte: Ordner wählen, je Projekt Steckbrief, Zustand, „Jetzt aktualisieren“, Notizen und Entfernen.
import { el, icon, badge, emptyState, loadingState, errorState } from "../ui.js";
import { formatDateTime } from "../format.js";
import { briefSections, briefStatusBadge } from "../project-format.js";

export const projectsView = {
  keys: () => ["projects", "projectBusy"],

  enter(ctx) {
    ctx.actions.loadProjects();
  },

  render(state, ctx) {
    const loadable = state.projects;
    const items = loadable?.data?.items;
    const busy = Boolean(state.projectBusy);
    const add = el("button", { class: "button", type: "button", disabled: busy, onclick: ctx.actions.addProject },
      icon("create_new_folder"), "Ordner hinzufügen");
    const intro = el("p", { class: "muted" },
      "Die App liest eingetragene Ordner nur und führt nichts daraus aus. Passt ein Thema, steht ein Einsatzvorschlag in der Folge.");
    if (!items) {
      if (loadable?.status === "error") {
        return errorState(`Projekte nicht verfügbar: ${loadable.error.message}`, { label: "Erneut versuchen", run: ctx.actions.loadProjects });
      }
      return loadingState("Lade Projekte …");
    }
    if (items.length === 0) {
      return el("div", { class: "projects" }, intro, emptyState("Noch kein Projekt eingetragen.", { label: "Ordner hinzufügen", run: ctx.actions.addProject }));
    }
    return el("div", { class: "projects" }, intro, el("div", { class: "detail__actions" }, add), el("div", { class: "cards" }, items.map((p) => card(p, ctx))));
  },
};

function card(project, ctx) {
  const sections = briefSections(project.brief);
  const notes = el("textarea", { class: "input", rows: "4", maxlength: "4000", "aria-label": `Notizen zu ${project.name}` });
  notes.value = project.notes ?? "";
  return el("section", { class: "card project", id: `project-${project.id}` },
    el("div", { class: "card__body" },
      el("div", { class: "card__meta" },
        badge(briefStatusBadge(project.briefStatus)),
        project.briefUpdatedAt ? el("span", {}, "Stand ", formatDateTime(project.briefUpdatedAt)) : null),
      el("h2", { class: "card__title" }, project.name),
      el("p", { class: "muted" }, icon("folder"), " ", project.path),
      sections ? brief(sections) : el("p", { class: "muted" }, "Noch kein Steckbrief."),
      el("label", {}, el("h4", {}, "Eigene Notizen"), notes),
      el("div", { class: "detail__actions" },
        el("button", { class: "button button--secondary", type: "button", onclick: () => ctx.actions.saveProjectNotes(project.id, notes.value) },
          icon("save"), "Notizen speichern"),
        el("button", { class: "button button--secondary", type: "button", onclick: () => ctx.actions.refreshBrief(project.id) },
          icon("refresh"), "Jetzt aktualisieren"),
        el("button", { class: "button button--danger", type: "button", onclick: () => ctx.actions.removeProject(project.id, project.name) },
          icon("delete"), "Entfernen"))));
}

function brief(s) {
  return el("dl", { class: "brief" },
    s.purpose ? [el("dt", {}, "Zweck"), el("dd", {}, s.purpose)] : null,
    s.stack ? [el("dt", {}, "Technik"), el("dd", {}, s.stack)] : null,
    s.structure ? [el("dt", {}, "Struktur"), el("dd", {}, s.structure)] : null,
    s.openIssues.length ? [el("dt", {}, "Baustellen"), el("dd", {}, el("ul", {}, s.openIssues.map((i) => el("li", {}, i))))] : null);
}
