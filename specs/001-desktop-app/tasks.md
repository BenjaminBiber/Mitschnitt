---

description: "Task list for Mitschnitt – persönlicher KI-Nachrichtendienst als Desktop-App"
---

# Tasks: Mitschnitt – persönlicher KI-Nachrichtendienst als Desktop-App

**Input**: Design documents from `specs/001-desktop-app/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md

**Tests**: Gefordert durch Constitution VI: Logik in `Mitschnitt.Core` bekommt xUnit-Tests im selben Task
(`tests/Mitschnitt.Core.Tests/<Bereich>/`), JS-Logikmodule `node --test`. Ein Task ist erst fertig, wenn
`dotnet build` ohne Warnungen und `dotnet test` grün sind.

**Organization**: Tasks sind nach User Story gruppiert. Jeder Task ist als eigenes Ticket gedacht
(ein Commit nach Conventional Commits, Spec-Dokumente bei Abweichung im selben Commit anpassen).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Kann parallel laufen (andere Dateien, keine offenen Abhängigkeiten)
- **[Story]**: Zugehörige User Story (US1–US6)

## Path Conventions

`src/Mitschnitt.Core/`, `src/Mitschnitt.App/`, `tests/Mitschnitt.Core.Tests/`, Web-Oberfläche unter
`src/Mitschnitt.App/Web/wwwroot/`, JS-Tests unter `src/Mitschnitt.App/Web/tests/` (siehe plan.md).

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Vorversuch und Repository-Grundgerüst nach dem Muster von CCTV-Tray

- [ ] T001 Vorversuch CLI nach quickstart.md V1/V2 durchführen: Skript `tools/claude-probe.ps1` ruft `claude` mit den Argumenten aus contracts/claude-aufruf.md auf (Schema-Aufruf ohne Tools, Websuche zu r/ClaudeAI, Hook-/MCP-Abschirmung) und speichert die rohen JSON-Antworten anonymisiert als Test-Fixtures unter `tests/Mitschnitt.Core.Tests/Claude/Fixtures/`; Ergebnisse (Feld des strukturierten Ergebnisses, Websuche unter `--restricted`, Form einer Limit-/Anmeldefehler-Antwort) in research.md › R2 nachtragen und contracts/claude-aufruf.md bei Abweichungen anpassen
- [ ] T002 Repository-Grundgerüst anlegen: `Mitschnitt.slnx`, `Directory.Build.props` (Version 0.1.0, Nullable, LangVersion latest, ImplicitUsings, TreatWarningsAsErrors, Deterministic), `Directory.Packages.props` (Central Package Management, Pakete aus plan.md › Primary Dependencies), `global.json` (Microsoft.Testing.Platform), `.editorconfig` und `.gitattributes` wie CCTV-Tray, `.gitignore` (bin, obj, artifacts, publish, Releases, *.user, .vs, .idea, graphify-out, `.claude/settings.local.json`)
- [ ] T003 Projekte anlegen: `src/Mitschnitt.Core/Mitschnitt.Core.csproj` (net10.0, Embedded Resources `Prompts/**`, `Storage/Migrations/*.sql`), `src/Mitschnitt.App/Mitschnitt.App.csproj` (net10.0-windows10.0.19041.0, WPF, WinExe, AssemblyName Mitschnitt, `app.manifest` PerMonitorV2, `Web/wwwroot/**` als Content), `tests/Mitschnitt.Core.Tests/Mitschnitt.Core.Tests.csproj` (xUnit v3, Microsoft.Extensions.TimeProvider.Testing); leeres Fenster startet, ein Platzhaltertest läuft
- [ ] T004 [P] Repo-Dokumente anlegen: `CLAUDE.md` (Quellen der Wahrheit, Befehle, Regeln wie CCTV-Tray: eine Klasse pro Datei, Logik in Core mit Tests, keine CDN-Ressourcen, Conventional Commits, nicht pushen in Tickets), `README.md` (Erstfassung: Was, Voraussetzungen inkl. `claude`-CLI, Installation, Entwicklung), `LICENSE` (MIT), `SECURITY.md`, `CHANGELOG.md`, `THIRD-PARTY-NOTICES.md` (Material Icons Apache-2.0, NAudio MIT, WebView2, Velopack)
- [ ] T005 [P] CI anlegen: `.github/workflows/build.yml` (push/PR: restore, build, `dotnet test`, `node --test`), `.github/workflows/release.yml` (wenn `<Version>` in Directory.Build.props auf `main` steigt: `dotnet publish` win-x64 self-contained → `vpk pack --framework webview2` → `vpk upload github`), nach dem Vorbild `RiderProjects/CCTV-Tray/.github/workflows/`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Speicher, Claude-Anbindung, Pipeline-Gerüst, Host und Oberflächen-Grundgerüst

**⚠️ CRITICAL**: Keine User Story vor Abschluss dieser Phase

- [ ] T006 [P] Einstellungen in `src/Mitschnitt.Core/Settings/` umsetzen: `AppSettings` (alle Felder aus contracts/settings.schema.json mit Defaults), `SettingsStore` (atomar schreiben, `.bak`, Schema-Version, Migration), `SettingsValidator` (Regeln aus data-model.md › Einstellungen) mit Tests in `tests/Mitschnitt.Core.Tests/Settings/`
- [x] T007 [P] SQLite-Grundlage in `src/Mitschnitt.Core/Storage/`: `Database` (Microsoft.Data.Sqlite, WAL, Fremdschlüssel an), Migrationsläufer mit Tabelle `schema_version`, `Migrations/0001_initial.sql` mit allen Tabellen, eindeutigen Schlüsseln und Indizes aus data-model.md (u. a. `sources.type`/`sources.value` eindeutig, `findings.external_id` je Quelle eindeutig, `candidates.topic_key` eindeutig, `ratings.episode_topic_id` eindeutig, partieller Unique-Index für höchstens einen Lauf mit `runs.status` RUNNING/PAUSED, `run_steps.run_id`+`step`+`item_key` eindeutig) mit Tests gegen eine temporäre Datenbank
- [ ] T008 Repositories in `src/Mitschnitt.Core/Storage/Repositories/` für alle Tabellen aus data-model.md (Quelle, Fundstück, Kandidat, Tipp, Interessenthema, Bewertung, Projekt, Lauf, run_steps, claude_calls, usage_ledger, Folge, Themenbeitrag, Aussprache) inkl. Statuswerte als Enums gemäß data-model.md (`candidates.status`, `runs.status`, `run_steps.status`, `tips.status`, `projects.brief_status`, `episodes.kind`) mit Tests in `tests/Mitschnitt.Core.Tests/Storage/`
- [x] T009 [P] Claude-Argumente und Auffinden in `src/Mitschnitt.Core/Claude/`: `ClaudeArguments` (feste und schrittabhängige Argumente, verbotene Argumente/Tools gemäß contracts/claude-aufruf.md werfen), `ClaudeExecutableLocator`, `ClaudeProfileLocator` (Standard + MCACC-Profile unter `~/.mcacc/profiles/*/claude`), Umgebungsbereinigung (API-Schlüssel-Variablen entfernen, `CLAUDE_CONFIG_DIR` setzen) mit Tests in `tests/Mitschnitt.Core.Tests/Claude/`
- [ ] T010 `ClaudeCliRunner` (`IClaudeRunner`) mit `ClaudeResultParser`, `SchemaValidator`, `UsageLimitDetector` und Klassifikation (Ok, SchemaError, Auth, NotInstalled, UsageLimit, Timeout, Error) in `src/Mitschnitt.Core/Claude/` gemäß contracts/claude-aufruf.md: stdin-Prompt, asynchrones Lesen, Zeitgrenze mit `Kill(entireProcessTree)`, Buchung in `claude_calls` (data-model.md › claude_calls), Vorprüfung (`--version`, Probeaufruf); Tests mit den Fixtures aus T001 und einem Fake-Prozessstarter; `FakeClaudeRunner` für spätere Tests in `tests/Mitschnitt.Core.Tests/Fakes/`
- [ ] T011 [P] `PromptLibrary` in `src/Mitschnitt.Core/Prompts/`: Laden von `Prompts/*.md` und `Schemas/*.json` als Embedded Resources mit Version, Platzhalter-Ersetzung, `QuoteBlock` (Fremdtext in `<quelle>` mit `<` → `<`), gemeinsame Regeln aus contracts/claude-aufruf.md › Prompt-Regeln und Stilregeln aus research.md › R14, mit Tests
- [x] T012 Pipeline-Gerüst in `src/Mitschnitt.Core/Pipeline/`: `IRunStep`, `RunOrchestrator` (Schrittfolge aus contracts/pipeline-schritte.md, Überspringen von DONE/SKIPPED, Element-Checkpoints über `run_steps.item_key`, Lauf-Status gemäß data-model.md › Zustandsübergänge, Hinweise in `runs.notes`), `RunCheckpointStore`, `RunLock` (Datenbank + `SemaphoreSlim`), `ProgressReporter`, Pausieren/Fortsetzen bei `UsageLimit`/kein Netz; Tests mit Dummy-Schritten für Fortsetzung, Einzellauf und Pause
- [ ] T013 [P] `UsageLedger` und `LimitPolicy` in `src/Mitschnitt.Core/Usage/`: Reservieren/Buchen/Freigeben je Dienst und Monat (data-model.md › usage_ledger), Prüfung vor kostenpflichtigen Aufrufen, Warnschwelle einmal je Monat und Dienst, Claude-Monatsübersicht aus `claude_calls` ohne Grenze; Tests in `tests/Mitschnitt.Core.Tests/Usage/`
- [x] T014 App-Host in `src/Mitschnitt.App/`: `Program.cs` (VelopackApp, Single-Instance mit Mutex + Named Pipe, Generic Host, Serilog nach `%AppData%\Mitschnitt\logs`), `App.xaml(.cs)` (DI, globale Exception-Handler), `Tray/TrayIconService` (Icon, Linksklick öffnet Fenster), `Shell/MainWindow` (schließen = verstecken), `Web/WebViewHost` (Virtual Hosts `app.mitschnitt.invalid` → wwwroot, `media.mitschnitt.invalid` → Medienordner, Herkunftsprüfung), `BridgeDispatcher` (Format aus contracts/webview-bridge.md, unbekannte Typen ignorieren); Dispatcher, Herkunftsprüfung, Pfade, Kommandozeile und Single-Instance liegen testbar in `src/Mitschnitt.Core/Bridge/` und `Hosting/`
- [ ] T015 [P] Web-Grundgerüst in `src/Mitschnitt.App/Web/wwwroot/`: `index.html`, `css/base.css` + `layout.css` (Kopfzeile, Reiter, Kacheln, Karten nach Biber-News-Arbeitsbereich und `Biber-News/design/news-anzeige`), `fonts/` Material Icons (gebündelt, mit Lizenz), `js/bridge.js` (Anfrage/Antwort mit id, Ereignisse), `js/router.js`, `js/state.js`, `js/format.js` (Datum, Dauer, Zahlen deutsch), Leer-/Lade-/Fehlerzustände; `node --test` für bridge, router, format in `src/Mitschnitt.App/Web/tests/`
- [x] T016 [P] Plattform-Dienste in `src/Mitschnitt.App/Platform/` und `Tray/`: `DpapiSecretStore` (`ISecretStore`, `secrets.dat`, CurrentUser, nie loggen), `TrayNotifier` (`INotifier` über H.NotifyIcon, Klick sendet `navigate`-Ereignis), `PowerEvents`

**Checkpoint**: Fenster mit leerer Oberfläche, Bridge, Speicher und getesteter Claude-Anbindung

---

## Phase 3: User Story 1 - Folge automatisch erhalten (Priority: P1) 🎯 MVP

**Goal**: Ein Lauf sammelt, wählt, analysiert, schreibt und vertont eine Folge; sie liegt im Archiv,
im Ausgabeordner und wird gemeldet – geplant, nachgeholt und manuell.

**Independent Test**: quickstart.md V4, V5, V7, V8 (manueller Lauf mit Seed-Quellen, Ersatzstimme und
ElevenLabs, Fortsetzung nach Beenden, Nachholen).

### Implementation for User Story 1

- [x] T017 [P] [US1] Startwerte in `src/Mitschnitt.Core/Storage/Seed/`: Themenkacheln und Startquellen aus research.md › R14 (data-model.md › Quelle.type, Quelle.is_showcase_source, Interessenthema.predefined), Aussprache-Startliste aus research.md › R8; idempotent beim ersten Start, mit Tests
- [x] T018 [P] [US1] Direkte Quellen in `src/Mitschnitt.Core/Sources/`: `ISource`, `HackerNewsSource`, `GitHubSource`, `YouTubeFeedSource`, `FeedSource`, `PageWatchSource` nach research.md › R7 mit Cursor je Quelle (data-model.md › Quelle.cursor) und `findings.fetch_path` DIRECT; Tests mit `FakeHttpHandler` und gespeicherten Antworten in `tests/Mitschnitt.Core.Tests/Sources/`
- [x] T019 [P] [US1] `PreviewImageResolver` in `src/Mitschnitt.Core/Sources/` (`og:image`/`twitter:image` aus dem HTML-Kopf, nur URL speichern) mit Tests
- [ ] T020 [P] [US1] `WebSearchSource` in `src/Mitschnitt.Core/Sources/` für Reddit und X über `IClaudeRunner` (Prompt `Prompts/websearch.md`, Schema `websearch.schema` aus contracts/pipeline-schritte.md): ein Aufruf je Quelle, Prüfung von Host und Datum im Aktualitätsfenster, `findings.fetch_path` WEB_SEARCH; Tests mit `FakeClaudeRunner`
- [x] T021 [P] [US1] `XApiSource` und `RedditApiSource` in `src/Mitschnitt.Core/Sources/` nach research.md › R5/R6: X-Kostenreservierung über `UsageLedger`, 402 → Monat gesperrt, `since_id`-Cursor, t.co-Auflösung, Höchstmengen aus `settings.xApi`; Reddit OAuth `client_credentials`; Schlüssel über `ISecretStore`; Tests mit `FakeHttpHandler`
- [x] T022 [P] [US1] Auswahl-Bausteine in `src/Mitschnitt.Core/Selection/`: `TopicKey` (Regeln aus research.md › R14), `CandidateMerger` (inkl. Update-Kandidaten `key#u<runId>`, data-model.md › Kandidat.topic_key, Kandidat.update_of_candidate_id), `FreshnessFilter` (ohne Datum nie zu alt, Tipps ausgenommen); Tests portiert aus Biber-News (`canonicalKey`, `age`)
- [x] T023 [P] [US1] `Ranker`, `ShowcaseSlots` und Gewichtsberechnung in `src/Mitschnitt.Core/Selection/` nach research.md › R14 (Tipps zuerst, `score × gewicht` ab `minScore`, `limit = min(maxTopics, floor(podcastZeichen/600))`, Showcase-Plätze, höchstens 2 je Hauptthema, Gewicht nur abgewählt 0,5 / ohne Thema 1,0); Tests portiert aus Biber-News (`selection`, `interestWeights`)
- [x] T024 [US1] Schritte `PRECHECK`, `COLLECT_DIRECT`, `COLLECT_WEB`, `COLLECT_X_API`, `MERGE` in `src/Mitschnitt.Core/Pipeline/Steps/` gemäß contracts/pipeline-schritte.md (Element-Checkpoints je Quelle, Ausfall als Hinweis, alle Quellen aus + keine Tipps → FAILED) mit Tests
- [x] T025 [US1] Schritt `PREFILTER` mit `Prompts/prefilter.md` und `prefilter.schema` in `src/Mitschnitt.Core/Pipeline/Steps/` (Pakete à 60, Themen mit Gewicht/abgewählt, behandelte Themen 60 Tage, Tipps nie REJECTED, Statuswechsel gemäß data-model.md › Kandidat.status) mit Tests
- [x] T026 [US1] Schritt `SELECT` und `CharacterBudget` in `src/Mitschnitt.Core/Pipeline/Steps/` bzw. `Speech/` (Budgetformel aus research.md › R8, Folge `FULL`/`SHORT`/`NOTHING` gemäß data-model.md › Folge.kind, Wiederverwendung bei Fortsetzung) mit Tests
- [x] T027 [US1] Schritt `ANALYZE` mit `Prompts/analyze.md` und `analyze.schema` in `src/Mitschnitt.Core/Pipeline/Steps/` (3 parallel, max. 6 Web-Aufrufe, Element-Checkpoint je Thema, Thema ohne belegte Aussage → DROPPED gemäß data-model.md › Themenbeitrag.facts, Vorschaubild über `PreviewImageResolver` falls nicht geliefert) mit Tests
- [x] T028 [US1] Schritt `SCRIPT` mit `Prompts/script.md`, `Prompts/script-fix.md` und `script.schema` in `src/Mitschnitt.Core/Pipeline/Steps/` plus Nachbearbeitung in `src/Mitschnitt.Core/Speech/ScriptPostProcessor.cs` (Begrüßung entfernen, Regiehinweise nach Sprechweise begrenzen, an Sprecherwechseln kürzen, Schlussblock nur bei Vorschlägen, Schlusssatz „Die Links findest du in der App“) nach research.md › R14; Tests portiert aus Biber-News (`dialogue`, `publicScript`)
- [x] T029 [P] [US1] Sprachdienst in `src/Mitschnitt.Core/Speech/`: `ISpeechSynthesizer`, `ElevenLabsDialogSynthesizer` (`/v1/text-to-dialogue`, `eleven_v3`, `mp3_44100_128`, stability je Sprechweise, `character-cost` buchen), `ScriptChunker` (≤ 2.000 Zeichen an Sprecherwechseln), `PronunciationLexicon` (nur im gesendeten Text), MP3-Verkettung mit NAudio in `Mp3Concatenator`; Tests mit `FakeHttpHandler`
- [x] T030 [P] [US1] Windows-Ersatzstimme und Encoder in `src/Mitschnitt.App/Platform/`: `WindowsSpeechSynthesizer` (WinRT, zwei deutsche Stimmen falls vorhanden, Regiehinweise entfernen), `MediaFoundationAudioEncoder` (`IAudioEncoder`, WAV → MP3)
- [x] T031 [US1] Schritte `SPEECH` und `FINALIZE` in `src/Mitschnitt.Core/Pipeline/Steps/` sowie `EpisodeExporter` in `src/Mitschnitt.Core/Delivery/` (Anbieterwahl und Ersatz nach research.md › R9, Element-Checkpoint je Abschnitt, Folge ohne Audio wenn keine Stimme, Export in Ausgabeordner ohne je dort zu löschen, Dateiname `Mitschnitt YYYY-MM-DD – <Titel>.mp3` mit ID3-Titel, Kandidaten COVERED, Benachrichtigung, Lauf-Status SUCCEEDED/PARTIAL/NOTHING gemäß data-model.md › Lauf.status) mit Tests
- [x] T032 [US1] Zeitplan in `src/Mitschnitt.Core/Scheduling/ScheduleCalculator.cs` (Termine, Vorlauf, jüngster verpasster Termin, Sammelfenster) mit Tests (`FakeTimeProvider`, Sommerzeit) sowie `src/Mitschnitt.App/Hosting/SchedulerHostedService.cs` und `PipelineHostedService.cs` (minütliche Prüfung, Fortsetzen offener Läufe beim Start, genau ein Nachhol-Lauf, Wiederprüfung nach Ruhezustand, unabhängig von der Stromquelle)
- [x] T033 [US1] Oberfläche für den MVP: Bridge-Handler `status.get`, `run.start`, `runs.get`, `episodes.list`, `episodes.get`, `episodes.delete`, `episodes.openFolder` in `src/Mitschnitt.App/Web/Handlers/` und Ansichten `js/views/header.js` (Status, Fortschritt, „Folge jetzt erzeugen“), `js/views/overview.js` (Grundfassung), `js/views/episodes.js` + `js/player.js` (Karten, Detail mit Themen, Vorschaubild, Belege, Links, Skript, Player über `media.mitschnitt.invalid`), `css/cards.css`, `css/player.css`; Ereignisse `run.progress`, `run.finished`, `navigate`; JS-Tests für reine Formatierungs-/Zustandslogik

**Checkpoint**: Eine Folge entsteht per Knopf, Termin und Nachholen; Archiv und Player funktionieren

---

## Phase 4: User Story 2 - Interessen einrichten und per Feedback verfeinern (Priority: P2)

**Goal**: Ersteinrichtung, Themenpflege und Bewertungen steuern die Auswahl.

**Independent Test**: quickstart.md V3, V16, V17.

### Implementation for User Story 2

- [x] T034 [US2] Bewertungslogik in `src/Mitschnitt.Core/Selection/InterestWeighting.cs` (hoch +0,1, runter −0,15 auf alle zugeordneten Themen, Grenzen 0,2–2,0, Rücknahme bei Änderung über data-model.md › Bewertung.applied_delta, Interessenthema.weight) und Übergabe der letzten 30 Bewertungen an `PREFILTER`; Tests portiert aus Biber-News
- [x] T035 [US2] Bewertungsknöpfe in der Folgenansicht (`js/views/episodes.js`) und Bridge-Handler `ratings.set` in `src/Mitschnitt.App/Web/Handlers/`
- [x] T036 [US2] Bereich „Themen“: Bridge-Handler `interests.*` und `js/views/interests.js` (Kacheln an/aus, eigene Themen anlegen/bearbeiten/löschen, Gewicht anzeigen; data-model.md › Interessenthema.name eindeutig)
- [x] T037 [US2] Ersteinrichtung: Bridge-Handler `onboarding.*`, `claude.profiles`, `claude.check`, `speech.voices`, `outputFolder.pick` und `js/views/onboarding.js` (Schritte aus contracts/ui-contract.md, mind. 3 Themen gemäß data-model.md › Interessenthema.selected, kein Lauf vor Abschluss; `PRECHECK` prüft `settings.onboardingCompleted`)

**Checkpoint**: Neue Installation führt durch die Einrichtung; Bewertungen verändern die Gewichte

---

## Phase 5: User Story 3 - Einsatzvorschläge für eigene Projekte (Priority: P3)

**Goal**: Steckbriefe aus lokalen Ordnern, Vorschläge je Thema und Schlussblock in der Folge.

**Independent Test**: quickstart.md V10, V11.

### Implementation for User Story 3

- [x] T038 [P] [US3] `ProjectSnapshotBuilder` in `src/Mitschnitt.Core/Projects/` nach research.md › R4 (Allowlist, Ausschlüsse, Geheimnis-Muster, Größenlimits, Baum als Text, Hash für data-model.md › Projekt.snapshot_hash); Tests mit temporären Ordnern inkl. `.env`, `node_modules`, Binärdateien
- [x] T039 [US3] `BriefService` mit `Prompts/brief.md` und `brief.schema` in `src/Mitschnitt.Core/Projects/` (Claude nur mit `Read,Glob,Grep` im Schnappschuss-Ordner, data-model.md › Projekt.brief ≤ 6.000 Zeichen, Projekt.brief_status, Notizen bleiben erhalten) und `src/Mitschnitt.App/Hosting/BriefRefreshHostedService.cs` (beim Eintragen, auf Wunsch, wöchentlich; nicht parallel zu Pipeline-Claude-Aufrufen); Tests
- [x] T040 [US3] Schritt `SUGGEST` mit `Prompts/suggest.md` und `suggest.schema` in `src/Mitschnitt.Core/Pipeline/Steps/` („passt nicht“ als Normalfall, data-model.md › Themenbeitrag.suggestion) und Übergabe der Vorschläge an `SCRIPT` für den Schlussblock; Tests
- [x] T041 [US3] Bereich „Projekte“: Bridge-Handler `projects.*` (nativer Ordnerdialog) und `js/views/projects.js` (Steckbrief, Status, „Jetzt aktualisieren“, Notizen, Entfernen löscht Steckbrief); Vorschläge in der Folgenansicht anzeigen

**Checkpoint**: Ein eingetragenes Projekt erzeugt passende Vorschläge in Text und Audio

---

## Phase 6: User Story 4 - Folgen und Lauf in der App steuern (Priority: P4)

**Goal**: Vollständige Verwaltung, Tray-Menü, Hauptschalter, Autostart.

**Independent Test**: quickstart.md V6, V15 sowie Quellen/Einstellungen ändern und im nächsten Lauf wiederfinden.

### Implementation for User Story 4

- [x] T042 [P] [US4] Bereich „Quellen“: Bridge-Handler `sources.*` und `js/views/sources.js` (gruppiert nach data-model.md › Quelle.type, an/aus, hinzufügen mit Validierung je Typ, letzter Abruf/Fehler/Abrufweg)
- [x] T043 [US4] Bereich „Einstellungen“ mit Reitern aus contracts/ui-contract.md: Bridge-Handler `settings.*`, `secrets.*` (Wert nur Richtung Host), `pronunciations.*`, `speech.preview` und `js/views/settings.js`, `css/forms.css`; Validierung über `SettingsValidator`
- [x] T044 [US4] Tray und Lebenszyklus vervollständigen: Kontextmenü aus contracts/ui-contract.md, Icon-Zustände, Tooltip, Hauptschalter, `AutostartService` (HKCU Run, `--background`), Beenden mit Rückfrage bei aktivem Lauf, Kommandozeile `--run-now`, Übersicht-Kacheln vollständig in `js/views/overview.js`

**Checkpoint**: Alles, was Läufe steuert, ist in der App pflegbar

---

## Phase 7: User Story 5 - Eigene Tipps einreichen (Priority: P5)

**Goal**: Links in der App einreichen; Vorrang in der nächsten Folge.

**Independent Test**: quickstart.md V9.

### Implementation for User Story 5

- [x] T045 [US5] Tipps Ende-zu-Ende: Validierung und Statuslogik in `src/Mitschnitt.Core/Tips/TipService.cs` (data-model.md › Tipp.url, Tipp.status), Übernahme offener Tipps in `MERGE` (`findings.fetch_path` TIP, zusammenführen gleicher Themen), Ablehnung mit Grund aus `ANALYZE`, Kennzeichen in der Folge; Bridge-Handler `tips.*` und `js/views/tips.js`; Tests

**Checkpoint**: Ein Tipp erscheint im nächsten Lauf oder wird mit Grund abgelehnt

---

## Phase 8: User Story 6 - Verbrauch, Limits und Meldungen (Priority: P6)

**Goal**: Verbrauch sichtbar, Limits wirksam, Meldungen verständlich.

**Independent Test**: quickstart.md V12, V13, V14.

### Implementation for User Story 6

- [x] T046 [US6] Bereich „Verbrauch“: Bridge-Handler `usage.month` und `js/views/usage.js` (Claude je Lauf/Schritt aus data-model.md › claude_calls, ElevenLabs/X gegen Limit aus usage_ledger), Ereignis `usage.warning`
- [x] T047 [US6] Meldungen und Limits Ende-zu-Ende prüfen und vervollständigen: Benachrichtigungstexte aus contracts/ui-contract.md für alle Anlässe, Warnung 80 %, X nur Websuche bei Limit, Ersatzstimme bei knappem Kontingent, Pause/Fortsetzung bei Abo-Limit und Netzausfall, „Lauf erneut anstoßen“ (`run.retry`); Integrationstests mit Fakes in `tests/Mitschnitt.Core.Tests/Pipeline/`

**Checkpoint**: Alle User Stories funktionieren unabhängig

---

## Phase 9: Polish & Cross-Cutting Concerns

- [x] T048 [P] `UpdateService` (Velopack, GitHub Releases `BenjaminBiber/Mitschnitt`) in `src/Mitschnitt.App/Updates/` und Reiter „Über/Updates“
- [x] T049 [P] Aufräumen in `src/Mitschnitt.Core/Storage/RetentionService.cs`: Fundstücke nach 90 Tagen (außer an Folgen gebundene), Claude-Arbeitsordner nach Erfolg sofort, nach Fehlern nach 7 Tagen; Tests
- [x] T050 Sicherheits- und Abschirmungsprüfung nach quickstart.md V2 und V18 (keine Hooks/MCP, keine Kindprozesse außer `claude`, kein lauschender Port, keine Schlüssel in Logs); Befunde beheben
- [x] T051 README fertigstellen (Funktionen, Screenshots, Installation, Einrichtung des `claude`-Profils, Datenschutz, Entwicklung, Lizenz) und vollständigen Quickstart-Durchlauf V1–V19 dokumentieren; Version auf 1.0.0 setzen

---

## Phase 10: Zustellung über Telegram (Klärung 2026-12-14)

- [x] T052 Spezifikation, R15, Bridge-Vertrag, Schema und V20 um die Telegram-Zustellung ergänzen (FR-053 bis FR-055)
- [x] T053 [P] `TelegramSettings`, Geheimnis `telegram`, `ITelegramApi`/`TelegramBotApi` und `TelegramReport` (Bericht als HTML, Aufteilung unter 4096 Zeichen) in `src/Mitschnitt.Core/Telegram/` mit Tests
- [x] T054 `TelegramService` (Status, Verbinden über `getUpdates`, Trennen, Testnachricht, Folge senden) und Zustellung in `FinalizeStep` (Fehler → Hinweis, `PARTIAL`) mit Tests
- [x] T055 Bridge-Handler `telegram.*`, Reiter „Telegram“ in den Einstellungen und „An Telegram senden“ in der Folge
- [x] T056 Anleitung „Telegram einrichten“ (Dialog mit fünf bebilderten Schritten) und Profil des Bots (`telegram.profile`: Name, Beschreibungen, Profilbild aus `bot-photo.jpg`) mit Tests

## Phase 11: Themenkatalog und Quellenvorschläge (Issue #3)

- [x] T057 Keine Startquellen; Themenkatalog `Interests/source-catalog.json` mit `SourceCatalogData` (Prüfung beim Laden), `SourceSuggestions`, `SourceKey`, `ISourceSuggestionFilter`, `SourceCatalog.AddMany`; Bridge `sources.suggestions`/`sources.addMany` statt `sources.addPack`; Ersteinrichtung „Quellen wählen“, Dialog „Vorschläge für meine Themen“, Themen-Knopf „Alle Vorschläge übernehmen“; FR-056, R16, V21; mit Tests
- [x] T058 Private Feeds für bezahlte Newsletter: `PrivateFeed` (Verweis `privat:<id>`, Geheimnis `feed:<id>`, `Redact`), `SourceProbe`, `SourceCatalog.AddPrivateFeedAsync`/`ReplacePrivateFeedAsync`, `FeedSource` löst den Verweis auf; Bridge `sources.addPrivateFeed`/`sources.replacePrivateFeed`; Dialog „Privater Feed“; FR-057, R17, V22; mit Tests
- [x] T059 Quellenvorschläge von Claude: Prompt `source-suggest.md` und Schema, `SourceSuggestionService` (nur `WebSearch,WebFetch`, Prüfung und Filter danach, nichts anlegen), Bridge `sources.suggestWithClaude`, Dialog „Von Claude vorschlagen lassen“ in Quellen und bei eigenen Themen; FR-058, R18, V23; mit Tests

## Phase 12: Sperrliste für Quellen (Issue #4)

- [x] T060 Spezifikation FR-059, R19, Datenmodell `source_blocks`, Verträge und V25 um die Sperrliste ergänzen
- [x] T061 [P] Migration `0004_source_blocks.sql`, `SourceBlockRepository`, `SourceBlockNormalizer`, `SourceBlocklist`, `SourceBlockCatalog` in `src/Mitschnitt.Core/` mit Tests
- [x] T062 Sperrliste in `COLLECT_*`, `MERGE` (Tipps `REJECTED`), `PREFILTER` und `ANALYZE` (Prompt `analyze` v4, mit Hintergrund aus Issue #5 v5, `--disallowedTools`, Belege aussortieren) mit Tests
- [x] T063 `SourceCatalog` (Pakete bzw. `AddMany`, Vorschlagsfilter `BlockedSourceSuggestions`, `BLOCKED`, `unblock`, `blocked`) und Bridge-Handler `blocks.*` mit Tests
- [x] T064 Sperrliste in den Quellen (ansehen, hinzufügen, aufheben, „Sperren“ an der Kachel), „Quelle sperren“ am Thema einer Folge, `blocklist-format.js` mit `node --test`

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: T001 zuerst (prüft Annahmen); T002 → T003; T004, T005 parallel nach T002
- **Foundational (Phase 2)**: nach Setup; T007 → T008; T009 → T010; T008 + T010 → T012; T014 → T015/T016
- **User Stories (Phase 3+)**: nach Phase 2; US1 ist Voraussetzung für US2–US6 (sie erweitern Pipeline und Oberfläche)
- **Polish**: nach den gewünschten Stories

### User Story Dependencies

- **US1 (P1)**: nach Phase 2 – MVP
- **US2 (P2)**: nach US1 (T025 Prefilter, T033 Folgenansicht)
- **US3 (P3)**: nach US1 (T028 Skript); unabhängig von US2
- **US4 (P4)**: nach US1; unabhängig von US2/US3
- **US5 (P5)**: nach US1 (T024 MERGE, T027 ANALYZE)
- **US6 (P6)**: nach US1; profitiert von US4 (Einstellungen)

### Within Each User Story

- Core-Bausteine mit Tests vor Pipeline-Schritten, Schritte vor Oberfläche
- Prompts und Schemas im selben Task wie der Schritt, der sie nutzt

### Parallel Opportunities

- Phase 2: T006, T007, T009, T011, T013 parallel; T015, T016 parallel nach T014
- US1: T017–T023 und T029, T030 parallel (verschiedene Ordner); danach T024 → T025 → T026 → T027 → T028 → T031; T032, T033 parallel zu den Schritten
- Nach US1: US3, US4, US5 parallel möglich (verschiedene Dateien, gemeinsame Bridge-Registrierung beachten)

---

## Parallel Example: User Story 1

```text
Gleichzeitig starten:
T018 Direkte Quellen (src/Mitschnitt.Core/Sources/)
T020 WebSearchSource (src/Mitschnitt.Core/Sources/WebSearchSource.cs)
T022 TopicKey/CandidateMerger/FreshnessFilter (src/Mitschnitt.Core/Selection/)
T029 Sprachdienst (src/Mitschnitt.Core/Speech/)
T030 Windows-Stimme + Encoder (src/Mitschnitt.App/Platform/)
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Phase 1 (mit Vorversuch T001) und Phase 2 abschließen
2. Phase 3 (US1) umsetzen
3. **Stopp und prüfen**: quickstart.md V4, V5, V7, V8
4. Erste Version 0.x veröffentlichen (Velopack) und im Alltag laufen lassen

### Incremental Delivery

1. US1 → MVP mit Seed-Interessen
2. US2 → Ersteinrichtung und Feedback
3. US3 → Einsatzvorschläge
4. US4 → vollständige Verwaltung
5. US5 → Tipps
6. US6 → Verbrauch und Meldungen
7. Polish → 1.0.0

---

## Notes

- [P] = andere Dateien, keine Abhängigkeiten
- Referenzcode: Biber-News-Plugin (Git-Bundle `RiderProjects\Biber-News\biber-news-portfolio.bundle`, Branch `feature/biber-news`, `src/plugins/biber-news`); Tests von dort mitportieren, wo angegeben
- Commit nach jedem Task; Spec-Dokumente bei Abweichungen im selben Commit anpassen
