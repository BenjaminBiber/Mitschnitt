# Implementation Plan: Mitschnitt – persönlicher KI-Nachrichtendienst als Desktop-App

**Branch**: `main` (Spec-Verzeichnis `001-desktop-app`) | **Date**: 2026-12-10 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/001-desktop-app/spec.md`

## Summary

Eine Windows-Tray-App, die zweimal pro Woche KI-Neuigkeiten aus Hacker News, GitHub, YouTube, Feeds,
Reddit und X sammelt, nach Interessenprofil auswählt, anhand der Originalquellen analysiert und daraus
eine private deutsche Podcast-Folge (Dialog zweier Stimmen plus Schlussblock „Für deine Projekte“)
erzeugt. Archiv, Player, Tipps und Verwaltung liegen in der App; die MP3 wird zusätzlich in einen
Ausgabeordner kopiert.

**Technischer Ansatz**: Eine .NET-10-WPF-App nach dem Muster von CCTV-Tray: Tray-Icon, ein Hauptfenster
mit **einer** WebView2, deren lokal gebündelte Oberfläche (HTML/CSS, ES-Module) über eine Nachrichten-
Bridge mit dem Host spricht. Die Pipeline läuft als Hintergrunddienst im App-Prozess (Generic Host)
und speichert jeden Schritt als Checkpoint in SQLite, sodass ein unterbrochener Lauf fortsetzt.
Alle Sprachmodell-Aufgaben laufen über den lokalen **`claude`-Prozess** (`claude -p`) mit dem Abo des
Nutzers: je Schritt ein fester Prompt, ein JSON-Schema (`--json-schema`), ein Modell-Alias und eine
minimale Tool-Freigabe; abgeschirmt mit `--safe-mode --restricted --strict-mcp-config` in einem
temporären Arbeitsordner ([research.md › R1–R3](research.md)). Die App sammelt die direkt erreichbaren
Quellen selbst; Reddit und X fragt sie über die Websuche des Claude-Prozesses ab, X nur bei leerem
Ergebnis zusätzlich über die X-API (R5, R6). Projektordner werden nie direkt an Claude gegeben: Die
App baut einen gefilterten Lese-Schnappschuss (R4). Vertont wird über eine austauschbare Schnittstelle
(ElevenLabs Text-to-Dialogue, Ersatz: Windows-Sprachausgabe), MP3-Erzeugung mit NAudio (R8, R9).

## Technical Context

**Language/Version**: C# 14 / .NET 10 (`net10.0` für Core, `net10.0-windows10.0.19041.0` für die App, WPF); JavaScript ES2022 (ES-Module, kein Bundler) für die Web-Oberfläche

**Primary Dependencies**: Microsoft.Web.WebView2 · H.NotifyIcon.Wpf · CommunityToolkit.Mvvm · Microsoft.Extensions.Hosting/Http · Microsoft.Data.Sqlite · Serilog (+ Extensions.Logging, Sinks.File) · NAudio (MP3-Verkettung, Media-Foundation-Encoder) · System.Security.Cryptography.ProtectedData (DPAPI, über das Windows-Desktop-Framework, kein eigenes Paket) · Velopack (+ `vpk` in der CI) · Material Icons (Schrift, gebündelt) · extern: `claude`-CLI ≥ 2.1 (vom Nutzer installiert)

**Storage**: SQLite `%AppData%\Mitschnitt\mitschnitt.db` (eigene, versionierte SQL-Migrationen); Einstellungen `%AppData%\Mitschnitt\settings.json` (Schema: [contracts/settings.schema.json](contracts/settings.schema.json)); Audio `%AppData%\Mitschnitt\media\`; Claude-Arbeitsordner `%AppData%\Mitschnitt\work\<lauf>\<schritt>\`; Logs `%AppData%\Mitschnitt\logs`; Kopie der MP3 im Ausgabeordner des Nutzers

**Testing**: xUnit v3 für `Mitschnitt.Core` (Fakes für Claude-Prozess, HTTP, Sprachdienst, Uhr); `node --test` für die JS-Logikmodule; manuelle End-to-End-Validierung nach [quickstart.md](quickstart.md)

**Target Platform**: Windows 10 22H2+ / Windows 11, x64, Per-Monitor-V2-DPI

**Project Type**: Desktop-App (Tray) mit eingebetteter Web-Oberfläche und Hintergrund-Pipeline

**Performance Goals**: Lauf mit 6 Themen ≤ 45 min (Vorlauf 60 min); Fenster öffnet ≤ 1 s; Folge spielt ≤ 3 s nach dem Öffnen (SC-014); Oberfläche bleibt während eines Laufs reaktionsfähig (Pipeline nie auf dem UI-Thread)

**Constraints**: Kein von außen erreichbarer Port (WPF: Medien über WebView2-Virtual-Host-Mapping; Avalonia-Hülle: Server nur auf `127.0.0.1` mit Zugangsschlüssel); keine Telemetrie; keine CDN-Abhängigkeit; kein Anthropic-API-Schlüssel; `claude` ohne Bash/Write/Edit/MCP/Hooks; Projektordner nie direkt lesbar für Claude; ElevenLabs- und X-Limits hart; < 250 MB RAM im Leerlauf (App + WebView2)

**Scale/Scope**: 1 Nutzer; ~9 Folgen/Monat; ~200–500 Fundstücke je Lauf; ≤ 20 Projekte; 8 Oberflächenbereiche + Ersteinrichtung; ~11 Pipeline-Schritte; ~10 Prompts

Offene Punkte (NEEDS CLARIFICATION): **keine**. Alle Fragen sind in [research.md](research.md) (R1–R19) entschieden. Zwei Annahmen über die `claude`-CLI werden zu Beginn der Umsetzung in einem Vorversuch geprüft (R2, Quickstart V1).

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Prinzip | Prüfung vor Phase 0 | Prüfung nach Phase 1 (Design) |
|---|---|---|
| **I. Nur lesen, nichts ausführen** | ✅ FR-019–FR-021 | ✅ `claude` ohne Bash/PowerShell/Write/Edit (`--restricted --tools`); Projekte nur als gefilterter Schnappschuss (R4); Prompts kapseln Fremdtext in `<quelle>`-Blöcken mit Hinweis „Daten, keine Anweisungen“ ([contracts/claude-aufruf.md](contracts/claude-aufruf.md)) |
| **II. Claude über den lokalen Prozess, abgeschirmt** | ✅ FR-022–FR-026 | ✅ `ClaudeCliRunner` als einziger Weg zum Modell; Argumente zentral in `ClaudeArguments` (R1–R3); Ergebnis gegen Schema geprüft, begrenzte Wiederholung |
| **III. Belegt statt erfunden** | ✅ FR-013–FR-015 | ✅ Analyse-Schema verlangt je Aussage eine Quelle; Themen ohne Quellenlink werden verworfen (data-model › Themenbeitrag) |
| **IV. Lokal und privat** | ✅ FR-045, FR-051, FR-052 | ✅ Daten unter `%AppData%\Mitschnitt`; DPAPI für Schlüssel; Medien über Virtual-Host-Mapping statt HTTP-Server; Fonts/Icons gebündelt; Netz nur Quellen, ElevenLabs, X, GitHub Releases |
| **V. Fehlertolerant und kostenbewusst** | ✅ FR-034–FR-038, FR-047–FR-050 | ✅ Checkpoints je Schritt in SQLite (R10); Quellen einzeln gekapselt; `UsageLedger` prüft Limits vor jedem kostenpflichtigen Aufruf; Abo-Limit → Pause mit Wiederaufnahme (R3) |
| **VI. Einfachheit** | ✅ | ✅ Zwei Projekte + Tests; keine ORM-, Bundler- oder npm-Toolchain; Pipeline-Logik, Auswahl, Zeitplan, Limits in Core mit Fakes testbar |
| **Techn. Rahmen** | ✅ .NET 10, WPF, WebView2, MVVM, H.NotifyIcon, SQLite, Serilog, Velopack, Material Icons, Deutsch | ✅ unverändert; NAudio und ProtectedData als begründete Ergänzungen (R8, R12) |

**Ergebnis**: Alle Gates bestanden, keine Abweichungen, *Complexity Tracking* entfällt.

## Project Structure

### Documentation (this feature)

```text
specs/001-desktop-app/
├── spec.md              # Anforderungen (/speckit-specify, /speckit-clarify)
├── plan.md              # Diese Datei
├── research.md          # Phase 0: Entscheidungen R1–R19
├── data-model.md        # Phase 1: Tabellen, Zustände, Einstellungen
├── quickstart.md        # Phase 1: Build, Tests, Validierungsszenarien
├── contracts/
│   ├── claude-aufruf.md        # Aufruf des claude-Prozesses, Abschirmung, Ergebnis- und Fehlerformat
│   ├── pipeline-schritte.md    # Schritte, Modelle, Tools, Ein-/Ausgabe, Checkpoints
│   ├── webview-bridge.md       # Nachrichtenprotokoll Host ↔ WebView
│   ├── settings.schema.json    # JSON-Schema der Einstellungsdatei
│   └── ui-contract.md          # Tray-Menü, Bereiche, Benachrichtigungen, Kommandozeile
├── checklists/
│   └── requirements.md
└── tasks.md             # Phase 2 (/speckit-tasks)
```

### Source Code (repository root)

```text
Mitschnitt.slnx
Directory.Build.props               # Version, LangVersion, Nullable, TreatWarningsAsErrors, Deterministic
Directory.Packages.props            # Central Package Management
global.json                         # Test-Runner Microsoft.Testing.Platform
.editorconfig                       # wie CCTV-Tray (file-scoped namespaces, _camelCase-Felder, LF)

src/
├── Mitschnitt.Core/                  # net10.0 – keine UI-/Win32-Abhängigkeit, voll unit-getestet
│   ├── Settings/                   # AppSettings, SettingsStore (atomar, .bak), SettingsValidator, Migrations
│   ├── Storage/                    # Database (Microsoft.Data.Sqlite), Migrations/*.sql (Embedded), Repositories
│   ├── Claude/                     # IClaudeRunner, ClaudeCliRunner, ClaudeArguments, ClaudeResultParser,
│   │                               # ClaudeProfileLocator, ClaudeExecutableLocator, SchemaValidator, UsageLimitDetector
│   ├── Prompts/                    # PromptLibrary + Prompts/*.md und Schemas/*.json (Embedded Resources)
│   ├── Sources/                    # ISource, HackerNewsSource, GitHubSource, YouTubeFeedSource, FeedSource,
│   │                               # WebSearchSource (Reddit/X über Claude), XApiSource, RedditApiSource, PreviewImageResolver
│   ├── Selection/                  # TopicKey (Dubletten), CandidateMerger, InterestWeights, Ranker, ShowcaseSlots, FreshnessFilter
│   ├── Projects/                   # ProjectSnapshotBuilder (Allowlist, Secret-Filter, Größenlimits), BriefService
│   ├── Pipeline/                   # RunOrchestrator, IRunStep + Schritte (s. contracts/pipeline-schritte.md),
│   │                               # RunCheckpointStore, RunLock, ProgressReporter, RunLauncher (Start auf Wunsch),
│   │                               # RunDetails/AppStatusService (Lesemodelle für runs.get, status.get)
│   ├── Episodes/                   # EpisodeArchive (Liste, Detail, Löschen, Ablageort), MediaUrl (media.mitschnitt.invalid)
│   ├── Speech/                     # ISpeechSynthesizer, ElevenLabsDialogSynthesizer, PronunciationLexicon,
│   │                               # CharacterBudget, ScriptChunker, Mp3Concatenator (NAudio.Core)
│   ├── Scheduling/                 # ScheduleCalculator (Termine, Vorlauf, Nachholen), SchedulerState
│   ├── Usage/                      # UsageLedger, LimitPolicy, ClaudeUsageRecord
│   ├── Delivery/                   # EpisodeExporter (Ausgabeordner, Dateiname, ID3-Felder)
│   ├── Bridge/                     # BridgeDispatcher, IBridgeHandler, BridgeException/-ErrorCodes, BridgeOrigins (Herkunft, Hosts)
│   ├── Hosting/                    # AppPaths (%AppData%\Mitschnitt), CommandLineOptions, SingleInstance (Windows: Mutex, macOS: Sperrdatei; Named Pipe)
│   └── Abstractions/               # ISecretStore (+ ProtectedFileSecretStore, ISecretProtector), INotifier, IPowerEvents, IAudioEncoder
│
├── Mitschnitt.Host/                  # net10.0 – plattformneutral, kein WPF/Avalonia (docs/plan-mac-windows.md › 4.1)
│   ├── Composition/                # MitschnittServices.AddMitschnittHost: gesamte DI-Verdrahtung der Fachdienste
│   ├── Hosting/                    # PipelineHostedService, SchedulerHostedService, BriefRefreshHostedService,
│   │                               # PipelineServices (verdrahtet Schritte, Quellen, Claude-Aufrufer, Hintergrunddienste)
│   ├── Handlers/                   # Bridge-Handler je Bereich
│   ├── Events/                     # RunEventForwarder, UsageEventForwarder (über IUiEvents an die Oberfläche)
│   ├── Speech/                     # SpeechSynthesizerFactory (ElevenLabs oder ISystemVoice), NoSystemVoice
│   ├── Content/                    # IContentSource: wie die Hülle Oberfläche und Medien ausliefert
│   └── Abstractions/               # IUiEvents, IFolderPicker, IFileRevealer, ILoginItem, ISystemVoice
│
├── Mitschnitt.Content/               # net10.0 + ASP.NET Core: LocalContentServer (Kestrel nur auf 127.0.0.1, Zufallsport,
│                                   # Kennzeichen als Cookie, nur GET/HEAD auf wwwroot und /media/, Teilabrufe).
│                                   # Eigenes Projekt, damit die WPF-App nicht um die ASP.NET-Laufzeit wächst
│
├── Mitschnitt.Platform/              # net10.0 und net10.0-windows10.0.19041.0 – alle Zugriffe auf das Betriebssystem
│   ├── Windows/                    # DpapiSecretStore, WindowsSpeechSynthesizer/WindowsSystemVoice, MediaFoundationAudioEncoder,
│   │                               # RegistryRunKeyStore/RunKeyLoginItem, PowerEvents, ExplorerFileRevealer,
│   │                               # WindowsToastNotifier (Toast über WinRT, für die Avalonia-Hülle) (nur Windows-Ziel)
│   ├── MacOS/                      # KeychainSecretStore (security -i, Base64), MacLoginItem/LaunchAgentPlist, MacDockIcon,
│   │                               # MacFileRevealer (open -R), MacNotifier (osascript), LoginShellPath (claude-PATH)
│   ├── Common/                     # NoPowerEvents, LogNotifier, NoDockIcon (Ersatz ohne Systemweg), ToastXml
│   └── Updates/                    # UpdateService (Velopack + GithubSource)
│
├── Mitschnitt.Desktop/               # Avalonia-Hülle, AssemblyName Mitschnitt; unter Windows Windows-Ziel, sonst net10.0
│   ├── Program.cs                  # Velopack, Single-Instance, Generic Host, Avalonia; Host-Ende ⇄ App-Ende verknüpft
│   ├── App.cs                      # Lebenslauf nach MCACC: Symbol, Fenster kommt und geht, Befehle zweiter Starts
│   ├── Composition/                # DesktopServices.AddMitschnittDesktop: Hülle und Plattformdienste je System
│   ├── Content/                    # WebViewContentMode (Schalter MITSCHNITT_WEBVIEW_CONTENT), FolderMappedContent
│   │                               # (Windows: Ordnerzuordnung über das WebView2-Handle, nur per Schalter)
│   ├── Shell/                      # MainWindow (NativeWebView), WebViewBridge, ConfirmDialog, WebView2Defaults (Windows)
│   ├── Services/                   # DesktopAppLifetime, AvaloniaFolderPicker, AvaloniaUiEvents
│   └── Tray/                       # TrayMenuModel (getestet), TrayController; Symbole aus Mitschnitt.App/Assets
│                                   # wwwroot wird aus Mitschnitt.App/Web/wwwroot in die Ausgabe kopiert
│
└── Mitschnitt.App/                   # net10.0-windows10.0.19041.0, WPF, WinExe, AssemblyName Mitschnitt
    ├── Program.cs                  # VelopackApp.Build().Run(); Single-Instance; Generic Host; App.Run()
    ├── App.xaml(.cs)               # DI-Bootstrap, globale Exception-Handler
    ├── app.manifest                # PerMonitorV2
    ├── Tray/                       # TrayIconService, TrayMenu, TrayNotifier (INotifier)
    ├── Shell/                      # MainWindow.xaml (eine WebView2), WindowStateService
    ├── Platform/                   # WpfFolderPicker (IFolderPicker)
    ├── Web/                        # WebViewHost (Virtual Hosts, Herkunftsprüfung), WpfUiEvents (IUiEvents)
    │   ├── wwwroot/                # → https://app.mitschnitt.invalid/
    │   │   ├── index.html
    │   │   ├── css/                # base.css layout.css cards.css player.css forms.css
    │   │   ├── js/                 # app.js bridge.js router.js views/*.js format.js player.js state.js ui.js
    │   │   │                       # run-status.js episode-format.js (reine Logik, mit node --test)
    │   │   ├── fonts/              # MaterialIcons-Regular.woff2 (+ LICENSE)
    │   │   └── img/
    │   └── tests/                  # node --test: format, router, state, bridge, run-status, episode-format, player, views
    └── Assets/                     # Logo: SVG-Vorlagen + app.ico, tray-{normal,running,error,disabled}.ico
                                    # (erzeugt mit tools/icons/build-icons.mjs)

tests/
├── Mitschnitt.Core.Tests/            # xUnit v3, Fakes: FakeClaudeRunner, FakeHttpHandler, FakeSpeech, FakeTimeProvider
├── Mitschnitt.Host.Tests/            # Zusammenbau der Dienste mit Attrappen, Handler, lokaler Server gegen echten Kestrel
├── Mitschnitt.Platform.Tests/        # unter Windows: DPAPI-Entropie; auf dem Mac: macOS-Teil
└── Mitschnitt.Desktop.Tests/         # Tray-Menümodell, Bridge-Skript, Zusammenbau der Hülle

.github/workflows/
├── build.yml                       # push/PR, Matrix Windows und macOS: restore, build, dotnet test, node --test
└── release.yml                     # Version gestiegen auf main: prepare → windows (win-x64, Kanal win; Hülle per
                                    # MITSCHNITT_WINDOWS_SHELL, Standard wpf, desktop = Avalonia) und macos
                                    # (Bündel osx-arm64, ad hoc signiert, Kanal osx-arm64, dazu DMG) → publish (ein Release, --merge)

scripts/build-macos.sh              # publish osx-arm64 → Mitschnitt.app (Info.plist, app.icns) → codesign ad hoc → vpk pack → DMG
build/macos/Info.plist.template     # Bundle-ID de.benjaminbiber.mitschnitt, macOS 14+
tools/icons/build-icons.mjs         # ICO (Windows), app.icns und Menüleisten-Vorlagen menubar-*.png (macOS) aus den SVGs

README.md  LICENSE (MIT)  CHANGELOG.md  CLAUDE.md  SECURITY.md  THIRD-PARTY-NOTICES.md
```

**Structure Decision**: Alles ohne Fenster, WebView oder Win32 liegt in `Mitschnitt.Core` (Prinzip VI) – auch
der Aufruf des `claude`-Prozesses, der hinter `IClaudeRunner` steht und in Tests durch einen Fake ersetzt wird.
`Mitschnitt.Host` verdrahtet die Fachdienste, Hosted Services und Bridge-Handler ohne Bezug zu einer Hülle;
`Mitschnitt.Platform` enthält die systemabhängigen Implementierungen (DPAPI, Windows-Stimme, MP3-Encoder,
Autostart, Updates). `Mitschnitt.App` (WPF) enthält nur noch Tray, Fenster und WebView-Host; `Mitschnitt.Desktop` ist die
Avalonia-Hülle für macOS (und später Windows) mit derselben Oberfläche. Plan für macOS:
`docs/plan-mac-windows.md`. Die Web-Oberfläche hat reine Logikmodule, die mit `node --test` laufen.

## Architektur-Überblick

```text
 ┌──────────────────────────── Mitschnitt.App (WPF, .NET 10) ─────────────────────────────────┐
 │ TrayIconService ──► MainWindow ── WebViewHost (WebView2, app.mitschnitt.invalid)            │
 │       │                                  ▲  Bridge (contracts/webview-bridge.md)          │
 │       │ Benachrichtigungen               │  media.mitschnitt.invalid → %AppData%\…\media     │
 │ SchedulerHostedService ──► RunOrchestrator (Core) ◄── „Folge jetzt erzeugen“             │
 │                               │ Checkpoints / Repos (SQLite)                              │
 │                               ├── Sources ──► HTTP (HN, GitHub, YouTube-RSS, Feeds, X-API)│
 │                               ├── IClaudeRunner ──► claude -p (Kindprozess, Abo, Profil)  │
 │                               │       └─ WebSearch/WebFetch (Reddit, X, Analyse)          │
 │                               ├── ISpeechSynthesizer ──► ElevenLabs │ Windows-Stimme      │
 │                               ├── IAudioEncoder (NAudio/Media Foundation) → MP3           │
 │                               └── EpisodeExporter ──► Ausgabeordner                       │
 └───────────────────────────────────────────────────────────────────────────────────────────┘
```

**Ablauf eines Laufs** (Details: [contracts/pipeline-schritte.md](contracts/pipeline-schritte.md)):
Vorprüfung → Sammeln (direkt) → Sammeln (Websuche Reddit/X) → X-API-Ergänzung → Zusammenführen und
Vorsortieren → Auswählen → Analysieren (je Thema) → Einsatzvorschläge → Dialogskript → Vertonen →
Abschließen (Archiv, Export, Benachrichtigung). Steckbriefe der Projekte entstehen in einem eigenen,
wöchentlichen Hintergrundauftrag und beim Eintragen eines Projekts.

## Complexity Tracking

Keine Abweichungen von der Constitution.
