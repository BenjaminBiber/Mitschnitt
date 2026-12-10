// Ersteinrichtung: Assistent mit Claude-Konto, Themen, Quellen, Projekten, Stimmen und Ausgabeordner. Vor dem Abschluss
// zeigt die App nur diesen Assistenten, und „Folge jetzt erzeugen“ bleibt gesperrt.
import { el, icon, loadingState, errorState } from "../ui.js";
import { ONBOARDING_STEPS, checkView, selectedCount, sourceRows, stepGate, stepLabel } from "../onboarding-format.js";
import { interestsView } from "./interests.js";

export const onboardingView = {
  /** Zustandsteile, deren Änderung die Ansicht neu zeichnet. */
  keys: () => ["onboarding", "onboardingState", "claudeProfiles", "voices", "interests", "interestForm"],

  enter(ctx) {
    ctx.actions.loadOnboarding();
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

    const step = ONBOARDING_STEPS[wizard.step] ?? ONBOARDING_STEPS[0];
    const last = wizard.step === ONBOARDING_STEPS.length - 1;
    const gateInput = () => ({ wizard, interests: state.interests?.data, state: loadable.data, elevenLabsKey: ctx.drafts.elevenLabsKey });
    const gate = stepGate(step.id, gateInput());
    const reason = el("p", { class: "muted onboarding__reason", "data-role": "gate" }, gate.ok ? "" : gate.reason);
    const next = el("button", {
      class: "button",
      type: "button",
      "data-action": last ? "onboarding-complete" : "onboarding-next",
      disabled: !gate.ok || wizard.busy === true,
      onclick: () => (last ? ctx.actions.completeOnboarding() : ctx.actions.setWizard({ step: wizard.step + 1, error: null })),
    }, last ? icon("check") : null, last ? (wizard.busy ? "Speichere …" : "Fertig") : "Weiter", last ? null : icon("arrow_forward"));
    // Die Schlüsseleingabe zeichnet nicht neu; Knopf und Hinweis werden direkt nachgeführt.
    const refreshGate = () => {
      const current = stepGate(step.id, gateInput());
      next.disabled = !current.ok || wizard.busy === true;
      reason.textContent = current.ok ? "" : current.reason;
    };

    return el("div", { class: "onboarding" },
      el("p", { class: "muted" }, "Willkommen bei Mitschnitt! Ein paar Angaben, dann erzeugt die App zweimal pro Woche deine KI-Folge. Vorher startet kein Lauf."),
      el("ol", { class: "onboarding__steps", "aria-label": "Schritte" }, ONBOARDING_STEPS.map((entry, index) =>
        el("li", {
          class: `onboarding__step${index === wizard.step ? " onboarding__step--current" : ""}${index < wizard.step ? " onboarding__step--done" : ""}`,
          "aria-current": index === wizard.step ? "step" : null,
        }, icon(index < wizard.step ? "check_circle" : entry.icon), el("span", {}, entry.title)))),
      el("section", { class: "section onboarding__body", "aria-label": stepLabel(wizard.step) },
        el("p", { class: "muted" }, stepLabel(wizard.step)),
        STEP_BODIES[step.id](state, ctx, wizard, loadable.data, refreshGate)),
      wizard.error ? el("p", { class: "form-error", role: "alert" }, icon("error_outline"), wizard.error) : null,
      el("div", { class: "onboarding__nav" },
        el("button", {
          class: "button button--secondary",
          type: "button",
          "data-action": "onboarding-back",
          disabled: wizard.step === 0 || wizard.busy === true,
          onclick: () => ctx.actions.setWizard({ step: wizard.step - 1, error: null }),
        }, icon("arrow_back"), "Zurück"),
        reason,
        next));
  },
};

const STEP_BODIES = {
  claude: claudeStep,
  interests: interestsStep,
  sources: sourcesStep,
  projects: projectsStep,
  speech: speechStep,
  output: outputStep,
};

function claudeStep(state, ctx, wizard) {
  const profiles = state.claudeProfiles?.data?.items ?? [];
  const result = checkView(wizard.check?.profile === wizard.profile ? wizard.check : null);
  return el("div", { class: "onboarding__content" },
    el("h2", {}, "Claude-Konto wählen und prüfen"),
    el("p", {}, "Mitschnitt nutzt dein Claude-Abo über das lokale Programm claude. Wähle das Konto und prüfe, ob es antwortet."),
    state.claudeProfiles?.status === "error"
      ? el("p", { class: "form-error" }, icon("error_outline"), `Konten nicht lesbar: ${state.claudeProfiles.error.message}`)
      : el("fieldset", { class: "onboarding__choices" }, el("legend", { class: "field__label" }, "Konto"),
        (profiles.length > 0 ? profiles : [{ key: wizard.profile, label: wizard.profile }]).map((profile) =>
          radio("claude-profile", profile.key, profile.label, wizard.profile === profile.key, () => ctx.actions.setWizard({ profile: profile.key, error: null })))),
    el("div", { class: "detail__actions" },
      el("button", { class: "button", type: "button", "data-action": "claude-check", disabled: wizard.checking === true, onclick: ctx.actions.checkClaude },
        icon(wizard.checking ? "hourglass_empty" : "verified"), wizard.checking ? "Prüfe … (bis zu 2 Minuten)" : "Prüfen")),
    result
      ? el("div", { class: `onboarding__check onboarding__check--${result.kind}`, role: result.kind === "error" ? "alert" : "status", "data-check": result.kind },
        icon(result.kind === "ok" ? "check_circle" : "error_outline"),
        el("div", {},
          el("strong", {}, result.title),
          result.hint ? el("p", {}, result.hint) : null,
          result.detail ? el("p", { class: "muted" }, "Meldung: ", result.detail) : null))
      : null);
}

function interestsStep(state, ctx, wizard, data) {
  const count = selectedCount(state.interests?.data, data);
  return el("div", { class: "onboarding__content" },
    el("h2", {}, "Themen auswählen"),
    el("p", {}, `Wähle mindestens ${data.minInterests} Themen, über die du hören möchtest – ausgewählt sind ${count}. Eigene Themen kannst du als Freitext anlegen.`),
    interestsView.render(state, ctx));
}

function sourcesStep(state, ctx, wizard, data) {
  const rows = sourceRows(data);
  return el("div", { class: "onboarding__content" },
    el("h2", {}, "Quellen prüfen"),
    el("p", {}, "Diese Quellen sind voreingestellt. Ändern kannst du sie jederzeit im Bereich „Quellen“."),
    rows.length > 0
      ? el("ul", { class: "onboarding__sources" }, rows.map((row) =>
        el("li", {}, el("strong", {}, row.label), " – ", row.text,
          row.names.length > 0 ? el("span", { class: "muted" }, ": ", row.names.join(", ")) : null)))
      : el("p", { class: "muted" }, "Keine Quellen eingetragen – Tipps und Websuche liefern trotzdem Themen."));
}

function projectsStep(state, ctx, wizard, data) {
  return el("div", { class: "onboarding__content" },
    el("h2", {}, "Projekte (optional)"),
    el("p", {}, "Trägst du eigene Projektordner ein, schlägt jede Folge vor, wo eine Neuigkeit in deinen Projekten hilft. Mitschnitt liest dazu nur einen gefilterten Ausschnitt – es baut oder startet nichts."),
    el("p", { class: "muted" }, data.projects > 0
      ? `Eingetragen: ${data.projects} ${data.projects === 1 ? "Projekt" : "Projekte"}.`
      : "Noch keine Projekte. Du kannst sie nach der Einrichtung im Bereich „Projekte“ hinzufügen oder diesen Schritt überspringen."));
}

function speechStep(state, ctx, wizard, data, refreshGate) {
  const voices = state.voices?.data;
  const windowsVoices = voices?.windows ?? [];
  const configured = data.elevenLabsConfigured || voices?.elevenLabsConfigured === true;
  const key = el("input", {
    id: "elevenlabs-key", class: "field__input", type: "password", autocomplete: "off", value: ctx.drafts.elevenLabsKey ?? "",
    oninput: (event) => { ctx.drafts.elevenLabsKey = event?.target?.value ?? key.value; refreshGate(); },
  });
  return el("div", { class: "onboarding__content" },
    el("h2", {}, "Stimmen"),
    el("p", {}, "ElevenLabs klingt natürlicher und ist optional. Ohne Schlüssel spricht eine Windows-Stimme."),
    el("fieldset", { class: "onboarding__choices" }, el("legend", { class: "field__label" }, "Sprachdienst"),
      radio("speech-provider", "windows", "Windows-Stimme (kostenlos, offline)", wizard.speechProvider === "windows", () => ctx.actions.setWizard({ speechProvider: "windows", error: null })),
      radio("speech-provider", "elevenlabs", "ElevenLabs", wizard.speechProvider === "elevenlabs", () => ctx.actions.setWizard({ speechProvider: "elevenlabs", error: null }))),
    wizard.speechProvider === "elevenlabs"
      ? (configured
        ? el("p", {}, icon("key"), " Ein ElevenLabs-Schlüssel ist hinterlegt.")
        : el("label", { class: "field", for: "elevenlabs-key" }, el("span", { class: "field__label" }, "ElevenLabs-Schlüssel (wird verschlüsselt gespeichert)"), key))
      : null,
    state.voices?.status === "error"
      ? el("p", { class: "muted" }, `Windows-Stimmen nicht lesbar: ${state.voices.error.message}`)
      : el("p", { class: "muted" }, windowsVoices.length > 0
        ? `Deutsche Windows-Stimmen: ${windowsVoices.map((voice) => voice.name).join(", ")}${wizard.speechProvider === "elevenlabs" ? " (Ersatz, falls ElevenLabs ausfällt)" : ""}.`
        : voices ? "Keine deutsche Windows-Stimme installiert – in den Windows-Einstellungen unter Zeit und Sprache › Sprache nachinstallieren." : "Lade Stimmen …"));
}

function outputStep(state, ctx, wizard) {
  return el("div", { class: "onboarding__content" },
    el("h2", {}, "Ausgabeordner"),
    el("p", {}, "Jede fertige Folge kann zusätzlich als MP3 in einen Ordner kopiert werden, etwa für dein Handy oder die Cloud."),
    el("p", { "data-role": "output-folder" }, icon("folder"), " ", wizard.outputFolder ?? "Kein Ausgabeordner – die Folgen bleiben im Archiv der App."),
    el("div", { class: "detail__actions" },
      el("button", { class: "button button--secondary", type: "button", "data-action": "pick-output", onclick: ctx.actions.pickOutputFolder }, icon("folder_open"), "Ordner wählen"),
      wizard.outputFolder
        ? el("button", { class: "button button--secondary", type: "button", onclick: () => ctx.actions.setWizard({ outputFolder: null }) }, "Keinen verwenden")
        : null),
    el("p", { class: "muted" }, "Mit „Fertig“ ist die Einrichtung abgeschlossen; danach kannst du die erste Folge erzeugen."));
}

function radio(name, value, label, checked, onchange) {
  const id = `${name}-${String(value).replace(/[^\w-]/g, "_")}`;
  return el("label", { class: "onboarding__choice", for: id },
    el("input", { id, type: "radio", name, value, checked, onchange }),
    el("span", {}, label));
}
