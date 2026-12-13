// Reine Logik für den Bereich „Projekte“: Steckbrief lesen, Zustand beschriften, Liste fortschreiben.

const STATUS = {
  PENDING: { label: "Steckbrief wird erstellt", kind: "muted" },
  READY: { label: "Steckbrief aktuell", kind: "accent" },
  STALE: { label: "Ordner fehlt oder ist unlesbar", kind: "warn" },
  FAILED: { label: "Steckbrief fehlgeschlagen", kind: "warn" },
};

/** Kennzeichen { label, kind } zum Zustand des Steckbriefs. */
export function briefStatusBadge(status) {
  return STATUS[status] ?? { label: "Zustand unbekannt", kind: "muted" };
}

/** Steckbrief als { purpose, stack, structure, openIssues[] } oder null, wenn nichts Lesbares vorliegt. */
export function briefSections(brief) {
  if (!brief || typeof brief !== "object") return null;
  const text = (value) => (typeof value === "string" && value.trim() !== "" ? value : null);
  const openIssues = Array.isArray(brief.openIssues) ? brief.openIssues.filter((i) => typeof i === "string" && i.trim() !== "") : [];
  const sections = { purpose: text(brief.purpose), stack: text(brief.stack), structure: text(brief.structure), openIssues };
  return sections.purpose || sections.stack || sections.structure || openIssues.length ? sections : null;
}

/** Ersetzt bzw. ergänzt ein Projekt in { items } und hält die Sortierung nach Name. */
export function withProject(list, project) {
  const items = (list?.items ?? []).filter((p) => p.id !== project.id);
  items.push(project);
  items.sort((a, b) => a.name.localeCompare(b.name, "de") || a.id - b.id);
  return { ...list, items };
}

/** { items } ohne das Projekt mit der ID. */
export function withoutProject(list, id) {
  return { ...list, items: (list?.items ?? []).filter((p) => p.id !== id) };
}
