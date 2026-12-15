// Hash-Router für die Reiter des Hauptfensters (contracts/ui-contract.md › Hauptfenster).

export const TABS = [
  { id: "overview", label: "Übersicht", icon: "dashboard" },
  { id: "digest", label: "Überblick", icon: "newspaper" },
  { id: "episodes", label: "Folgen", icon: "podcasts" },
  { id: "tips", label: "Tipps", icon: "lightbulb" },
  { id: "sources", label: "Quellen", icon: "rss_feed" },
  { id: "interests", label: "Themen", icon: "interests" },
  { id: "projects", label: "Projekte", icon: "folder" },
  { id: "usage", label: "Verbrauch", icon: "query_stats" },
  { id: "settings", label: "Einstellungen", icon: "settings" },
];

export const DEFAULT_TAB = "overview";

/** Zerlegt "#/episodes/12" bzw. "episodes/12" in { tab, params }; Unbekanntes führt zur Übersicht. */
export function parseRoute(hash) {
  const path = String(hash ?? "").replace(/^#?\/?/, "");
  const parts = path.split("/").filter((part) => part.length > 0).map(decodeURIComponent);
  const tab = parts[0];
  if (!tab || !TABS.some((t) => t.id === tab)) {
    return { tab: DEFAULT_TAB, params: [] };
  }
  return { tab, params: parts.slice(1) };
}

/** Baut den Hash zu einem Reiter und optionalen Parametern. */
export function buildRoute(tab, ...params) {
  return "#/" + [tab, ...params.map((p) => encodeURIComponent(String(p)))].join("/");
}

/** Beobachtet den Hash eines Fensters und ruft onChange mit der zerlegten Route auf. */
export function createRouter(win, onChange) {
  const notify = () => onChange(parseRoute(win.location.hash));
  win.addEventListener("hashchange", notify);
  return {
    start: notify,
    navigate(route) {
      const hash = route.startsWith("#") ? route : "#/" + route.replace(/^\/+/, "");
      if (win.location.hash === hash) {
        notify();
      } else {
        win.location.hash = hash;
      }
    },
  };
}
