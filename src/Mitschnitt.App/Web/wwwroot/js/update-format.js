// Reine Logik für „Über & Updates“: Zustand des Update-Vorgangs (Bridge `update.*`) in Texte und Schaltflächen übersetzen.

const DATE_TIME = new Intl.DateTimeFormat("de-DE", { dateStyle: "medium", timeStyle: "short" });

/**
 * Beschreibt den Zustand für die Anzeige:
 * { kind, title, detail, canCheck, canInstall, busy, progress }; kind: accent, warn, muted.
 */
export function describeUpdate(state) {
  const checked = state.checkedAt ? `Zuletzt geprüft: ${DATE_TIME.format(new Date(state.checkedAt))}.` : null;
  switch (state.status) {
    case "NotInstalled":
      return view("muted", "Updates sind nur in der installierten Version möglich.",
        "Diese Instanz läuft nicht aus dem Installer (z. B. aus dem Entwicklungsordner).", { canCheck: false });
    case "Checking":
      return view("muted", "Suche nach Updates …", null, { canCheck: false, busy: true });
    case "UpToDate":
      return view("accent", "Mitschnitt ist auf dem neuesten Stand.", checked, { canCheck: true });
    case "Available":
      return view("accent", `Version ${state.availableVersion} ist verfügbar.`, checked, { canCheck: true, canInstall: true });
    case "Downloading":
      return view("muted", `Version ${state.availableVersion} wird geladen …`, `${state.progress ?? 0} % – danach startet Mitschnitt neu.`,
        { canCheck: false, busy: true, progress: state.progress ?? 0 });
    case "Ready":
      return view("accent", "Update geladen – Mitschnitt startet neu.", null, { canCheck: false, busy: true, progress: 100 });
    case "Error":
      return view("warn", state.error ?? "Beim Update ist ein Fehler aufgetreten.", null, { canCheck: true, canInstall: Boolean(state.availableVersion) });
    default:
      return view("muted", "Noch nicht nach Updates gesucht.", null, { canCheck: true });
  }
}

/** Release-Hinweise als Absätze (leere Zeilen trennen, Markdown-Zeichen am Zeilenanfang entfernt); leer bei fehlendem Text. */
export function releaseNoteLines(notes) {
  if (typeof notes !== "string") return [];
  return notes
    .split(/\r?\n/)
    .map((line) => line.replace(/^\s*(#{1,6}\s+|[-*]\s+)/, "").trim())
    .filter((line) => line !== "");
}

function view(kind, title, detail, flags) {
  return { kind, title, detail, canCheck: false, canInstall: false, busy: false, progress: null, ...flags };
}
