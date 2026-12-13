// Projekte: eine Karte je Projekt mit Zustand, Zweck als Leitsatz und Steckbrief als Zeilen; die drei Aktionen stehen als
// Fußleiste immer am unteren Kartenrand. Hinzufügen und Notizen laufen über den Dialog.
import { el, icon, badge, sprite, pageBar, emptyState, loadingState, errorState } from "../ui.js";
import { dialogField, openDialog } from "../dialog.js";
import { formatDateTime } from "../format.js";
import { briefSections, briefStatusBadge } from "../project-format.js";

const NOTES_MAX = 4000;
const INTRO = "Die App liest eingetragene Ordner nur und führt nichts daraus aus. Passt ein Thema, steht ein Einsatzvorschlag in der Folge.";

export const projectsView = {
  keys: () => ["projects"],

  enter(ctx) {
    ctx.actions.loadProjects();
  },

  render(state, ctx) {
    const loadable = state.projects;
    const items = loadable?.data?.items;
    if (!items) {
      if (loadable?.status === "error") {
        return errorState(`Projekte nicht verfügbar: ${loadable.error.message}`, { label: "Erneut versuchen", run: ctx.actions.loadProjects });
      }
      return loadingState("Lade Projekte …");
    }
    const add = () => openProjectDialog(ctx);
    if (items.length === 0) {
      return el("div", { class: "projects" }, el("p", { class: "muted" }, INTRO), emptyState("Noch kein Projekt eingetragen.", { label: "Projekt hinzufügen", run: add }));
    }
    const ready = items.filter((project) => briefSections(project.brief)).length;
    return el("div", { class: "projects" },
      pageBar(INTRO, [`${items.length} ${items.length === 1 ? "Projekt" : "Projekte"}`, `${ready} mit Steckbrief`],
        el("button", { class: "button", type: "button", "data-action": "project-add", onclick: add }, icon("create_new_folder"), "Projekt hinzufügen")),
      el("div", { class: "cards" }, items.map((project) => card(project, ctx))));
  },
};

function card(project, ctx) {
  const sections = briefSections(project.brief);
  const pending = project.briefStatus === "PENDING";
  return el("article", { class: "card project", id: `project-${project.id}` },
    el("header", { class: "project__head" },
      el("div", { class: "card__meta" },
        badge(briefStatusBadge(project.briefStatus)),
        project.briefUpdatedAt ? el("span", {}, "Stand ", formatDateTime(project.briefUpdatedAt)) : null),
      el("h2", { class: "card__title" }, project.name),
      el("p", { class: "project__path", title: project.path }, icon("folder"), el("span", {}, project.path))),
    el("div", { class: "project__body" },
      sections ? brief(sections)
        : el("p", { class: `project__pending${pending ? " is-busy" : ""}` }, sprite("i-reel"), el("span", {}, pending ? "Steckbrief wird erstellt …" : "Noch kein Steckbrief.")),
      project.notes ? el("div", { class: "project__notes" }, el("span", { class: "label" }, "Notizen"), el("p", {}, project.notes)) : null),
    el("footer", { class: "project__foot" },
      el("button", { type: "button", "data-action": "notes", "data-project": project.id, onclick: () => openNotesDialog(ctx, project) }, icon("edit_note"), "Notizen"),
      el("button", { type: "button", "data-action": "refresh", onclick: () => ctx.actions.refreshBrief(project.id) }, icon("refresh"), "Aktualisieren"),
      el("button", { class: "is-danger", type: "button", "data-action": "remove", onclick: () => ctx.actions.removeProject(project.id, project.name) },
        icon("delete"), "Entfernen")));
}

/** Der Zweck steht als Leitsatz ohne Beschriftung, Technik, Struktur und Baustellen als Zeilen darunter. */
function brief(s) {
  const fact = (label, value) => el("div", {}, el("dt", {}, label), el("dd", {}, value));
  return [
    s.purpose ? el("p", { class: "project__purpose" }, s.purpose) : null,
    s.stack || s.structure || s.openIssues.length ? el("dl", { class: "project__facts" },
      s.stack ? fact("Technik", s.stack) : null,
      s.structure ? fact("Struktur", s.structure) : null,
      s.openIssues.length ? fact("Baustellen", el("ul", {}, s.openIssues.map((issue) => el("li", {}, issue)))) : null) : null,
  ];
}

/** Dialog „Projekt hinzufügen“: Pfad eintippen oder über den nativen Ordnerdialog holen, Notizen dazu. */
function openProjectDialog(ctx) {
  const path = el("input", { id: "project-path", class: "input", type: "text", placeholder: "C:\\Projekte\\…", autocomplete: "off", spellcheck: "false" });
  const notes = el("textarea", { id: "project-notes", class: "field__input", rows: 3, maxlength: NOTES_MAX });
  const pick = el("button", {
    class: "button button--secondary", type: "button", "data-action": "project-pick",
    onclick: async () => {
      pick.disabled = true;
      const picked = await ctx.actions.pickProjectFolder();
      pick.disabled = false;
      if (picked) path.value = picked;
      path.focus?.();
    },
  }, icon("folder_open"), "Ordner wählen");
  return openDialog({
    area: "Projekte", title: "Projekt hinzufügen",
    intro: "Mitschnitt liest den Ordner nur als gefilterten Ausschnitt und führt nichts daraus aus. Der Steckbrief entsteht nach dem Hinzufügen im Hintergrund.",
    body: [
      el("div", { class: "field" }, el("label", { class: "field__label", for: "project-path" }, "Ordner"), el("div", { class: "field__row" }, path, pick)),
      dialogField("project-notes", "Notizen (optional)", notes, "Was die Einsatzvorschläge über das Projekt wissen sollen."),
    ],
    submitIcon: "create_new_folder", submitLabel: "Hinzufügen", focus: path, returnFocus: "[data-action=project-add]",
    onSubmit: () => (String(path.value ?? "").trim() === "" ? "Bitte einen Ordner angeben oder wählen."
      : ctx.actions.addProject({ path: path.value, notes: notes.value })),
  });
}

/** Dialog „Notizen zu <Projekt>“. */
function openNotesDialog(ctx, project) {
  const notes = el("textarea", { id: "project-notes", class: "field__input", rows: 6, maxlength: NOTES_MAX }, project.notes ?? "");
  return openDialog({
    area: "Projekte", title: `Notizen zu ${project.name}`,
    intro: "Eigene Hinweise fließen in die Einsatzvorschläge ein. Leere Notizen werden gelöscht.",
    body: [dialogField("project-notes", "Notizen", notes)],
    submitIcon: "save", submitLabel: "Speichern", focus: notes, returnFocus: `[data-project="${project.id}"]`,
    onSubmit: () => ctx.actions.saveProjectNotes(project.id, notes.value),
  });
}
