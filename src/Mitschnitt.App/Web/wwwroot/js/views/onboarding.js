// Ersteinrichtung: Assistent mit Claude-Konto, Themen, Quellen, Projekten, Stimmen und Ausgabeordner. Vor dem Abschluss
// zeigt die App nur diesen Assistenten, und „Folge jetzt erzeugen“ bleibt gesperrt.
// Links stehen die sechs Schritte als nummerierte Leiste; beim Wechsel läuft das orange Feld beim alten Schritt nach links
// aus und wächst beim neuen von links nach rechts (wie der Lesefortschritt in „Inhalt der Folge“). Rechts der Schritt mit
// großer Nummer. Die Zeichen kommen aus dem eigenen SVG-Vorrat (Haken, Pfeile, Spule).
import { el, icon, sprite, loadingState, errorState } from "../ui.js";
import { ONBOARDING_STEPS, checkView, sourceRows, stepGate } from "../onboarding-format.js";
import { initialPicks, suggestionSummary, togglePick } from "../suggestion-format.js";
import { suggestionList } from "./suggestion-list.js";
import { interestsView } from "./interests.js";
import { platformOf, systemTexts } from "../platform.js";

const pad = (n) => String(n).padStart(2, "0");
let lastStep = null; // zuletzt gezeigter Schritt; ein anderer Wert beim nächsten Zeichnen löst die Bewegung aus

export const onboardingView = {
  /** Zustandsteile, deren Änderung die Ansicht neu zeichnet. */
  keys: () => ["onboarding", "onboardingState", "claudeProfiles", "voices", "interests", "sourceSuggestions"],

  enter(ctx) {
    ctx.actions.loadOnboarding();
  },

  leave() {
    lastStep = null;
  },

  render(state, ctx) {
    const loadable = state.onboardingState;
    const wizard = state.onboarding;
    if (!loadable?.data || !wizard) {
      if (loadable?.status === "error") {
        return errorState(`Ersteinrichtung nicht verfügbar: ${loadable.error.message}`, { label: "Erneut versuchen", run: ctx.actions.loadOnboarding });
      }
      return loadingState("Lade Ersteinrichtung …");
    }

    const count = ONBOARDING_STEPS.length;
    const index = ONBOARDING_STEPS[wizard.step] ? wizard.step : 0;
    const step = ONBOARDING_STEPS[index];
    const last = index === count - 1;
    const gateInput = () => ({ wizard, interests: state.interests?.data, state: loadable.data, suggestions: state.sourceSuggestions, elevenLabsKey: ctx.drafts.elevenLabsKey, platform: platformOf(state.version) });
    const gate = stepGate(step.id, gateInput());
    const reason = el("p", { class: "muted onboarding__reason", "data-role": "gate" }, gate.ok ? "" : gate.reason);
    const next = el("button", {
      class: "button",
      type: "button",
      "data-action": last ? "onboarding-complete" : "onboarding-next",
      disabled: !gate.ok || wizard.busy === true,
      onclick: () => (last ? ctx.actions.completeOnboarding()
        : step.id === "sources" ? ctx.actions.adoptOnboardingSources(index) : ctx.actions.goToStep(index + 1)),
    }, last ? (wizard.busy ? "Speichere …" : "Fertig") : "Weiter", sprite(last ? "i-check" : "i-arrow", null));
    // Die Schlüsseleingabe zeichnet nicht neu; Knopf und Hinweis werden direkt nachgeführt.
    const refreshGate = () => {
      const current = stepGate(step.id, gateInput());
      next.disabled = !current.ok || wizard.busy === true;
      reason.textContent = current.ok ? "" : current.reason;
    };

    const body = STEP_BODIES[step.id](state, ctx, wizard, loadable.data, refreshGate);
    const rail = el("aside", { class: "wizard__rail" },
      el("ol", { class: "wizard__steps", "aria-label": "Schritte" }, ONBOARDING_STEPS.map((entry, i) => railStep(entry, i, index, wizard, ctx))));
    const stage = el("div", { class: "wizard__stage" },
      el("header", { class: "wizard__head" },
        el("span", { class: "wizard__big", "aria-hidden": "true" }, pad(index + 1)),
        el("div", {}, el("h2", {}, body.title, body.optional ? el("span", { class: "wizard__optional" }, "optional") : null))),
      el("div", { class: "onboarding__content" }, body.content));

    const from = lastStep;
    lastStep = index;
    // Nach dem Einhängen, vor dem nächsten Bild: Wechsel in der Schrittleiste und Einfahren des Inhalts anstoßen.
    queueMicrotask(() => animateStep(rail, stage, from, index));

    return el("div", { class: "onboarding" },
      el("p", { class: "onboarding__lead" }, "Willkommen bei Mitschnitt. Sechs kurze Schritte, dann erzeugt die App zweimal pro Woche deine KI-Folge. Vorher startet kein Lauf."),
      el("div", { class: "wizard" },
        rail,
        el("section", { class: "wizard__panel", "aria-label": `Schritt ${index + 1} von ${count}: ${body.title}` },
          stage,
          wizard.error ? el("p", { class: "form-error", role: "alert" }, icon("error_outline"), wizard.error) : null,
          el("div", { class: "onboarding__nav" },
            el("button", {
              class: "button button--secondary",
              type: "button",
              "data-action": "onboarding-back",
              disabled: index === 0 || wizard.busy === true,
              onclick: () => ctx.actions.goToStep(index - 1),
            }, sprite("i-arrow-l", null), "Zurück"),
            reason,
            next))));
  },
};

/** Zeile der Schrittleiste: erledigte Schritte tragen einen Haken und führen zurück, der aktuelle ist orange hinterlegt. */
function railStep(entry, i, current, wizard, ctx) {
  const state = i < current ? "done" : i === current ? "current" : "todo";
  const inner = [
    el("span", { class: "wizard__no" }, pad(i + 1)),
    el("span", { class: "wizard__name" }, entry.title),
    el("span", { class: "wizard__mark" }, state === "done" ? sprite("i-check", null) : null),
  ];
  return el("li", { class: `wizard__step is-${state}`, "aria-current": state === "current" ? "step" : null },
    state === "done"
      ? el("button", {
        type: "button", "data-action": "onboarding-goto", title: `Zurück zu „${entry.title}“`, disabled: wizard.busy === true,
        onclick: () => ctx.actions.goToStep(i),
      }, inner)
      : el("span", {}, inner));
}

/**
 * Das orange Feld (--f) steht über CSS auf dem aktuellen Schritt. Kam der Wechsel von einem anderen Schritt, steht es
 * zuerst dort und läuft nach links aus, während es beim neuen von links nach rechts wächst; der Inhalt fährt aus der
 * Richtung des Wechsels ein. Ohne Layout (Tests, nicht eingehängt) passiert nichts.
 */
function animateStep(rail, stage, from, to) {
  if (!rail.isConnected || from === null || from === to) return;
  const rows = [...rail.querySelectorAll(".wizard__step")];
  if (!rows[from] || !rows[to]) return;
  rail.classList.add("is-static");
  rows[from].style.setProperty("--f", "1");
  rows[to].style.setProperty("--f", "0");
  void rail.offsetWidth;
  rail.classList.remove("is-static");
  rail.classList.add("is-moving");
  rows[from].style.setProperty("--f", "0");
  rows[to].style.setProperty("--f", "1");
  rows.slice(from, to).forEach((row, i) => { // vorwärts: die Haken der eben erledigten Schritte zeichnen sich
    row.classList.add("is-fresh");
    row.style.setProperty("--i", String(i));
  });
  stage.style.setProperty("--dir", to > from ? "1" : "-1");
  stage.classList.add("is-entering");
}

const STEP_BODIES = {
  claude: claudeStep,
  interests: interestsStep,
  sources: sourcesStep,
  projects: projectsStep,
  speech: speechStep,
  output: outputStep,
};

/** Auswahlkachel statt Optionsfeld: Kästchen mit Haken, Name, eine Zeile Erklärung. */
function choice(name, value, label, text, checked, onchange) {
  const id = `${name}-${String(value).replace(/[^\w-]/g, "_")}`;
  return el("label", { class: "choice", for: id },
    el("input", { id, type: "radio", name, value, checked, onchange }),
    el("span", { class: "choice__mark", "aria-hidden": "true" }, sprite("i-check", null)),
    el("span", { class: "choice__name" }, label),
    text ? el("span", { class: "choice__text" }, text) : null);
}

const choices = (legend, ...tiles) => el("fieldset", { class: "choices" }, el("legend", { class: "field__label" }, legend), el("div", { class: "choice-tiles" }, tiles));

function claudeStep(state, ctx, wizard) {
  const profiles = state.claudeProfiles?.data?.items ?? [];
  const result = checkView(wizard.check?.profile === wizard.profile ? wizard.check : null);
  return { title: "Claude-Konto wählen und prüfen", content: [
    el("p", {}, "Mitschnitt nutzt dein Claude-Abo über das lokale Programm claude. Wähle das Konto und prüfe, ob es antwortet."),
    state.claudeProfiles?.status === "error"
      ? el("p", { class: "form-error" }, icon("error_outline"), `Konten nicht lesbar: ${state.claudeProfiles.error.message}`)
      : choices("Konto", (profiles.length > 0 ? profiles : [{ key: wizard.profile, label: wizard.profile, isStandard: wizard.profile === "standard" }]).map((profile) =>
        choice("claude-profile", profile.key, profile.label, profile.isStandard ? "Das Konto, mit dem claude sonst läuft." : "MCACC-Profil unter ~/.mcacc/profiles.",
          wizard.profile === profile.key, () => ctx.actions.setWizard({ profile: profile.key, error: null })))),
    el("div", { class: "wizard__check" },
      el("button", { class: "button", type: "button", "data-action": "claude-check", disabled: wizard.checking === true, onclick: ctx.actions.checkClaude },
        wizard.checking ? [sprite("i-reel", "is-spin"), "Prüfe … (bis zu 2 Minuten)"] : ["Konto prüfen", sprite("i-arrow", null)])),
    result
      ? el("div", { class: `onboarding__check onboarding__check--${result.kind}`, role: result.kind === "error" ? "alert" : "status", "data-check": result.kind },
        result.kind === "ok" ? el("i", { class: "onboarding__check-mark" }, sprite("i-check", null)) : icon("error_outline"),
        el("div", {},
          el("strong", {}, result.title),
          result.hint ? el("p", {}, result.hint) : null,
          result.detail ? el("p", { class: "muted" }, "Meldung: ", result.detail) : null))
      : null,
  ] };
}

function interestsStep(state, ctx, wizard, data) {
  return { title: "Themen auswählen", content: [
    el("p", {}, `Wähle mindestens ${data.minInterests} Themen, über die du hören möchtest. Jeder Kanal mit mindestens einem gewählten Thema wird eingeschaltet; eigene Kanäle und Themen legst du als Freitext an.`),
    interestsView.render(state, ctx, { setup: true }),
  ] };
}

function sourcesStep(state, ctx, wizard, data) {
  const rows = sourceRows(data);
  const loadable = state.sourceSuggestions;
  const items = loadable?.data?.items;
  const there = rows.length > 0
    ? el("ul", { class: "wizard__rows" }, rows.map((row) =>
      el("li", {}, el("strong", {}, row.label), el("span", { class: "wizard__count" }, row.text), el("span", { class: "muted" }, row.names.join(" · ")))))
    : null;
  let list;
  if (!items) {
    list = loadable?.status === "error"
      ? errorState(`Vorschläge nicht verfügbar: ${loadable.error.message}`, { label: "Erneut versuchen", run: ctx.actions.loadSuggestions })
      : loadingState("Lade Vorschläge …");
  } else if (items.length === 0) {
    list = el("p", { class: "wizard__path is-empty" }, "Zu deinen Themen kennt der Katalog keine Quellen. Unter „Quellen“ kannst du später eigene eintragen; Tipps und Websuche liefern trotzdem Themen.");
  } else {
    const picks = wizard.picks ?? initialPicks(items);
    list = [
      el("p", { class: "muted" }, `${suggestionSummary(items)} · ${picks.length} angehakt`),
      suggestionList(items, picks, (key, on) => ctx.actions.setWizard({ picks: togglePick(picks, key, on) }), "onboarding-source"),
    ];
  }
  return { title: "Quellen wählen", content: [
    el("p", {}, "Diese Quellen passen zu den gewählten Themen. Angehakte Quellen werden mit „Weiter“ eingetragen, kostenpflichtige sind nicht vorgewählt. Ändern kannst du sie jederzeit im Bereich „Quellen“."),
    there ? el("h4", {}, "Schon eingetragen") : null,
    there,
    list,
  ] };
}

function projectsStep(state, ctx, wizard, data) {
  return { title: "Projekte", optional: true, content: [
    el("p", {}, "Trägst du eigene Projektordner ein, schlägt jede Folge vor, wo eine Neuigkeit in deinen Projekten hilft. Mitschnitt liest dazu nur einen gefilterten Ausschnitt – es baut oder startet nichts."),
    el("p", { class: `wizard__path${data.projects > 0 ? "" : " is-empty"}` }, data.projects > 0
      ? `Eingetragen: ${data.projects} ${data.projects === 1 ? "Projekt" : "Projekte"}.`
      : "Noch keine Projekte. Du kannst sie nach der Einrichtung im Bereich „Projekte“ hinzufügen oder diesen Schritt überspringen."),
  ] };
}

function speechStep(state, ctx, wizard, data, refreshGate) {
  const voices = state.voices?.data;
  const windowsVoices = voices?.windows ?? [];
  const configured = data.elevenLabsConfigured || voices?.elevenLabsConfigured === true;
  const eleven = wizard.speechProvider === "elevenlabs";
  const texts = systemTexts(platformOf(state.version));
  const key = el("input", {
    id: "elevenlabs-key", class: "field__input", type: "password", autocomplete: "off", value: ctx.drafts.elevenLabsKey ?? "",
    oninput: (event) => { ctx.drafts.elevenLabsKey = event?.target?.value ?? key.value; refreshGate(); },
  });
  return { title: "Stimmen", optional: true, content: [
    el("p", {}, texts.onboardingIntro),
    choices("Sprachdienst",
      choice("speech-provider", "windows", texts.fallbackProvider, texts.fallbackChoice, !eleven, () => ctx.actions.setWizard({ speechProvider: "windows", error: null })),
      choice("speech-provider", "elevenlabs", "ElevenLabs", texts.elevenLabsChoice, eleven,
        () => ctx.actions.setWizard({ speechProvider: "elevenlabs", error: null }))),
    eleven
      ? (configured
        ? el("p", { class: "wizard__ok" }, el("i", {}, sprite("i-check", null)), el("span", {}, "Ein ElevenLabs-Schlüssel ist hinterlegt."))
        : el("label", { class: "field wizard__key", for: "elevenlabs-key" }, el("span", { class: "field__label" }, "ElevenLabs-Schlüssel"), key,
          el("span", { class: "field__hint" }, "Wird verschlüsselt gespeichert und nie wieder angezeigt.")))
      : null,
    !texts.hasSystemVoice ? null
      : state.voices?.status === "error"
      ? el("p", { class: "muted" }, `Windows-Stimmen nicht lesbar: ${state.voices.error.message}`)
      : el("p", { class: "muted" }, windowsVoices.length > 0
        ? `Deutsche Windows-Stimmen: ${windowsVoices.map((voice) => voice.name).join(", ")}${eleven ? " (Ersatz, falls ElevenLabs ausfällt)" : ""}.`
        : voices ? "Keine deutsche Windows-Stimme installiert – in den Windows-Einstellungen unter Zeit und Sprache › Sprache nachinstallieren." : "Lade Stimmen …"),
  ] };
}

function outputStep(state, ctx, wizard) {
  return { title: "Ausgabeordner", optional: true, content: [
    el("p", {}, "Jede fertige Folge kann zusätzlich als MP3 in einen Ordner kopiert werden, etwa für dein Handy oder die Cloud."),
    el("p", { class: `wizard__path${wizard.outputFolder ? "" : " is-empty"}`, "data-role": "output-folder" },
      wizard.outputFolder ?? "Kein Ausgabeordner – die Folgen bleiben im Archiv der App."),
    el("div", { class: "detail__actions" },
      el("button", { class: "button button--secondary", type: "button", "data-action": "pick-output", onclick: ctx.actions.pickOutputFolder }, "Ordner wählen", sprite("i-arrow", null)),
      wizard.outputFolder
        ? el("button", { class: "button button--secondary", type: "button", onclick: () => ctx.actions.setWizard({ outputFolder: null }) }, "Keinen verwenden")
        : null),
    el("p", { class: "muted" }, "Mit „Fertig“ ist die Einrichtung abgeschlossen; danach kannst du die erste Folge erzeugen."),
  ] };
}
