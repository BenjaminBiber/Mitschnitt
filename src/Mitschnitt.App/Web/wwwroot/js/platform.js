// Beschriftungen, die vom Betriebssystem abhängen (docs/plan-mac-windows.md › 2.3). Ohne DOM.
// Die Plattform meldet app.version; fehlt sie (ältere Hülle, noch nicht geladen), gilt Windows wie bisher.

const TEXTS = {
  windows: {
    hasSystemVoice: true,
    autostart: "Mit Windows starten",
    fallbackProvider: "Windows-Stimme",
    fallbackNote: "Ohne ElevenLabs-Schlüssel (Reiter Zugänge) oder bei erreichtem Limit spricht automatisch die Windows-Stimme.",
    onboardingIntro: "ElevenLabs klingt natürlicher und ist optional. Ohne Schlüssel spricht eine Windows-Stimme.",
    fallbackChoice: "Kostenlos und offline.",
    elevenLabsChoice: "Natürlicher Klang. Braucht einen Schlüssel; die Windows-Stimme bleibt Ersatz.",
    keyMissing: "Für ElevenLabs einen Schlüssel eingeben – oder die Windows-Stimme wählen.",
  },
  macos: {
    hasSystemVoice: false,
    autostart: "Bei der Anmeldung starten",
    fallbackProvider: "Ohne Stimme",
    fallbackNote: "Ohne ElevenLabs-Schlüssel (Reiter Zugänge) oder bei erreichtem Limit entsteht die Folge ohne Audio, nur als Skript.",
    onboardingIntro: "ElevenLabs spricht die Folge und ist optional. Ohne Schlüssel entsteht die Folge als Skript ohne Audio.",
    fallbackChoice: "Die Folge entsteht als Skript ohne Audio.",
    elevenLabsChoice: "Natürlicher Klang. Braucht einen Schlüssel.",
    keyMissing: "Für ElevenLabs einen Schlüssel eingeben – oder „Ohne Stimme“ wählen.",
  },
};

/** Plattform aus dem Ladezustand oder der Antwort von app.version: "macos" oder "windows". */
export function platformOf(version) {
  const platform = version?.data?.platform ?? version?.platform;
  return platform === "macos" ? "macos" : "windows";
}

/** Texte und Fähigkeiten der Plattform. */
export function systemTexts(platform) {
  return TEXTS[platform === "macos" ? "macos" : "windows"];
}
