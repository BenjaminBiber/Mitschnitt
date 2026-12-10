// Einstieg der Oberfläche: Kopfzeile, Reiter, Router und Bridge. Die Ansichten der Bereiche folgen in späteren Aufgaben.
import { createBridge, webviewTransport } from "./bridge.js";
import { createRouter, TABS, buildRoute } from "./router.js";
import { createStore, idle, loadInto } from "./state.js";
import { el, icon, emptyState, loadingState, errorState } from "./ui.js";

const bridge = createBridge(webviewTransport(window));
const store = createStore({ route: null, version: idle() });

const tabsNav = document.getElementById("tabs");
const main = document.getElementById("view");
const versionLabel = document.getElementById("app-version");

for (const tab of TABS) {
  tabsNav.append(el("a", { class: "tab", href: buildRoute(tab.id), "data-tab": tab.id }, icon(tab.icon), el("span", {}, tab.label)));
}

const router = createRouter(window, (route) => store.set({ route }));
bridge.on("navigate", (payload) => payload?.route && router.navigate(payload.route));

function render(state) {
  const route = state.route;
  if (!route) return;
  for (const link of tabsNav.querySelectorAll(".tab")) {
    const active = link.dataset.tab === route.tab;
    link.classList.toggle("tab--active", active);
    if (active) link.setAttribute("aria-current", "page");
    else link.removeAttribute("aria-current");
  }

  const version = state.version;
  versionLabel.textContent = version.status === "ready" ? `Version ${version.data.version}` : "";

  const tab = TABS.find((t) => t.id === route.tab);
  main.replaceChildren(el("h1", { class: "view__title" }, tab.label), renderBody(version));
}

function renderBody(version) {
  if (version.status === "loading" || version.status === "idle") return loadingState("Verbinde mit der App …");
  if (version.status === "error") {
    return errorState(`Keine Verbindung zur App: ${version.error.message}`, { label: "Erneut versuchen", run: loadVersion });
  }
  return emptyState("Dieser Bereich ist noch leer.");
}

function loadVersion() {
  return loadInto(store, "version", () => bridge.request("app.version"));
}

store.subscribe(render);
router.start();
loadVersion();
