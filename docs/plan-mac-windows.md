# Plan: Mitschnitt auf macOS und Windows – Avalonia-Hülle, Oberfläche 1:1

Stand: 2026-12-13, dritte Fassung. Dieser Plan enthält keinen Code. Umgesetzt wird erst nach Freigabe.

**Entschieden im Gespräch:**

1. Die Anzeige wird **1:1 übernommen**. Das geht nur, wenn das heutige HTML/CSS/JavaScript aus `Web/wwwroot`
   weiterverwendet wird. Ein Nachbau in XAML ist verworfen.
2. Die App wird eine **Avalonia-App nach dem Muster von MCACC**: ein Prozess, Symbol im Infobereich bzw. in der
   Menüleiste, Fenster schließen heißt verstecken. Das Fenster enthält ein WebView mit der heutigen Oberfläche.
3. Dafür liefert die App die Oberfläche auf dem Mac vorerst über einen **Server nur auf `127.0.0.1`** aus.

Verworfen wurden damit: Photino.NET (kein Release seit Januar 2025, keine Teilabrufe für den Player, Fenster auf dem
Mac nicht versteckbar), die Trennung in Hintergrunddienst und Fenster (nur wegen Photino nötig), der XAML-Nachbau.

Aussagen über Mitschnitt und MCACC beruhen auf gelesenen Dateien (jeweils genannt). Aussagen über fremde Bibliotheken
stammen aus der Recherche vom 13.12.2026; was dort nicht an einer Quelle bestätigt wurde, ist als **ungeprüft**
markiert und wird im Vorversuch (Schritt 0) nachgewiesen.

## 1. Kurzfassung

- **Hülle:** Avalonia 12 (12.2.1, MIT, .NET 10) mit dem offiziellen `Avalonia.Controls.WebView` (12.1.2, MIT;
  WebView2 unter Windows, WKWebView auf dem Mac). Avalonia zeichnet nur das Fenster und das Symbol-Menü; alles
  Sichtbare bleibt HTML.
- **Oberfläche:** `wwwroot` bleibt, wie es ist. Geändert werden nur drei Stellen in der Logik (Bridge-Transport,
  Audio-Adresse, zwei systemabhängige Beschriftungen). Kein CSS wird angefasst.
- **Bridge:** Das Nachrichtenformat aus `contracts/webview-bridge.md` und alle Bridge-Handler bleiben. Sie laufen im
  selben Prozess wie heute.
- **Ein Prozess:** Zeitplan, Läufe und Steckbriefe bleiben Hosted Services. Autostart startet die App versteckt.
- **Aus MCACC übernehmbar:** Lebenszyklus mit verstecktem Fenster, Tray-Steuerung für beide Systeme, Dock-Symbol
  ein/aus, Autostart über LaunchAgent, Single-Instance, Mac-Bündel mit Ad-hoc-Signatur, Aufbau des Release-Workflows.
- **Größtes Risiko für „1:1“:** Unter Windows rendert Chromium (WebView2), auf dem Mac WebKit (WKWebView). Dieselben
  Dateien können in Einzelheiten anders aussehen. Der Vorversuch vergleicht deshalb jeden Bereich Bild für Bild.
- **Die WPF-App bleibt bis zum Gleichstand** das, was unter Windows ausgeliefert wird, und baut nach jedem Schritt.
  Paket-ID, Kanal, Programmname, Datenordner und DPAPI-Entropie bleiben unverändert.

## 2. Ausgangslage

### 2.1 Was heute an Windows hängt (`src/Mitschnitt.App`, WPF)

| Stelle | Inhalt | Schicksal |
|---|---|---|
| `Mitschnitt.App.csproj` | `UseWPF`, `WinExe`, Ziel `net10.0-windows10.0.19041.0`, Pakete `Microsoft.Web.WebView2`, `H.NotifyIcon.Wpf`, `NAudio`, `Velopack` | neues Avalonia-Projekt |
| `Program.cs` | Einstieg, Velopack, `SingleInstance`, NewsPlug-Übernahme, `System.Windows.MessageBox`, Serilog, **gesamte DI-Verdrahtung** | Verdrahtung wandert in ein gemeinsames Projekt; Einstieg neu nach MCACC-Muster |
| `App.xaml(.cs)` | WPF-Anwendung, Tray-Ereignisse, Befehle zweiter Starts, Rückfrage beim Beenden, `ApplyAutostart()` nur beim Start | Avalonia-`App` |
| `Shell/MainWindow.xaml(.cs)` | Fenster mit einer `WebView2`; Schließen versteckt | Avalonia-Fenster mit `NativeWebView` |
| `Web/WebViewHost.cs` | `SetVirtualHostNameToFolderMapping` für `app.mitschnitt.invalid` (→ `wwwroot`) und `media.mitschnitt.invalid` (→ Medienordner); Herkunftsprüfung über `e.Source`; `NavigationStarting`/`NewWindowRequested` (Weblinks öffnen im Browser); `PostWebMessageAsJson` | neu geschrieben für Avalonia-WebView (Abschnitt 4.3) |
| `Web/RunEventForwarder.cs`, `UsageEventForwarder.cs` | Ereignisse über den WPF-`Dispatcher` an die WebView | bleiben, gegen eine Schnittstelle statt `WebViewHost` |
| `Web/Handlers/*` (51 Dateien, Stand 13.12.2026) | Bridge-Handler. Windows-gebunden sind vier: `ProjectsPickFolderHandler`, `OutputFolderPickHandler` (`Microsoft.Win32.OpenFolderDialog`), `EpisodesOpenFolderHandler` (`explorer.exe /select`), `SpeechVoicesHandler` (WinRT-Stimmen) | **bleiben alle**; die vier nutzen künftig Schnittstellen |
| `Web/wwwroot/*`, `Web/tests/*` | Oberfläche und 20 JS-Testdateien | **bleiben** |
| `Tray/*` | `H.NotifyIcon.Wpf`, `DispatcherTimer`, Sprechblasen mit Klick-Ziel | neu mit Avalonia `TrayIcon` |
| `Platform/DpapiSecretStore`, `DpapiSecretProtector` | DPAPI `CurrentUser`, Entropie `NewsPlug.secrets.v1`, Datei `secrets.dat` | **unverändert**, nur verschoben |
| `Platform/RegistryRunKeyStore` | Autostart `HKCU\…\Run` | unverändert, verschoben |
| `Platform/WindowsSpeechSynthesizer` | Ersatzstimme über WinRT | unverändert, verschoben |
| `Platform/MediaFoundationAudioEncoder` | WAV → MP3 | unverändert, verschoben |
| `Platform/PowerEvents` | `Microsoft.Win32.SystemEvents` | unverändert, verschoben |
| `Updates/UpdateService.cs` | Velopack `UpdateManager` mit `GithubSource` | unverändert, verschoben |
| `Hosting/*` | Pipeline-, Scheduler-, Steckbrief-Dienst, `PipelineServices`; kein Windows-Code | verschoben |

### 2.2 Windows-Annahmen im Kern (`src/Mitschnitt.Core`)

Die Tests wurden für diesen Plan auf dem Mac ausgeführt (.NET SDK 10.0.404). Die sechs bekannten Fehler:

| Test | Ursache |
|---|---|
| `ClaudeExecutableLocator` (1) | Sucht `claude.exe`/`claude.cmd` in `PATH`, `%USERPROFILE%\.local\bin`, `%APPDATA%\npm`; Tests mit Windows-Pfaden |
| `EpisodeExporter`-Dateiname (1), `FinalizeStep` (2) | `CleanTitle` nutzt `Path.GetInvalidFileNameChars()`; auf dem Mac sind `:`, `"`, `?` erlaubt |
| `SingleInstance` (2) | Pipes sind auf dem Mac Unix-Sockets im Temp-Ordner; mit dem langen Testnamen überschreitet der Pfad 104 Zeichen |

Weiter: `AutostartService`/`IRunKeyStore` (Modell „Name → Befehlszeile“ passt nur zur Registry),
`ISpeechVoices.WindowsAvailable` und die Benennung „Windows“ für die Ersatzstimme, `SystemClaudeProcessStarter`
(erbt die Umgebung; bei Start über `launchd` fehlt der `PATH` der Shell), `Bridge/BridgeOrigins.cs` und
`Episodes/MediaUrl.cs` (feste Adressen `https://app.mitschnitt.invalid` und `https://media.mitschnitt.invalid`).
`AppPaths` funktioniert auf dem Mac ohne Änderung (`~/Library/Application Support/Mitschnitt`).

### 2.3 Stellen in der Oberfläche, die an der Hülle hängen

| Datei | Bindung | Änderung |
|---|---|---|
| `js/bridge.js` | Transport nur über `window.chrome.webview`; der Transport ist schon austauschbar (`createBridge(transport)`) | zweiter Transport für die Avalonia-Hülle |
| `js/episode-format.js`, `js/player.js` | Audio nur von `https://media.mitschnitt.invalid` | zusätzlich die Medienadresse der neuen Hülle zulassen |
| `index.html` | CSP `media-src 'self' https://media.mitschnitt.invalid`; `<script type="module">` | bleibt; `'self'` deckt die neue Medienadresse ab |
| `js/views/settings.js`, `onboarding.js`, `settings-form.js`, `onboarding-format.js` | Texte „Windows-Stimme“, „Mit Windows starten“ | Beschriftung nach System |
| `js/ui.js` | Weblinks als `<a target="_blank">`; geöffnet vom Host | bleibt; die Hülle fängt sie ab wie heute |

Die Oberfläche nutzt kein `localStorage`; ein neuer WebView-Datenordner verliert nichts.

## 3. Bausteine und Befunde

### 3.1 Avalonia-WebView

`Avalonia.Controls.WebView` 12.1.2 (Repository `AvaloniaUI/Avalonia.Controls.WebView`, MIT, Ziele net8.0/net10.0):

| Bedarf | Befund |
|---|---|
| Nachrichten Web → Host | JS-Funktion `invokeCSharpAction(data)`; Ereignis `WebMessageReceived` mit `Body` (nur Text) |
| Nachrichten Host → Web | `InvokeScript(string)` |
| Herkunft einer Nachricht | **nicht verfügbar** (heute prüft `WebViewHost` `e.Source`) |
| Navigation sperren | `NavigationStarted` mit `Cancel`, `NewWindowRequested` mit `Handled`, auf beiden Systemen |
| Bearbeiten-Kürzel | `TryGetCommandManager()` (Kopieren, Einfügen, Alles auswählen …) |
| Entwicklerwerkzeuge | `EnableDevTools` |
| Lokale Dateien ohne Server | **fehlt.** Kein eigenes Schema, keine Ordnerzuordnung; `WebResourceRequested` kann nicht antworten und meldet auf dem Mac nur Navigationen. Pull Request #99 („Custom Schemes“, mit Teilabrufen) ist offen |
| Zugriff auf das Original | Windows: `IWindowsWebView2PlatformHandle.CoreWebView2` (Zeiger). Ob sich darüber `SetVirtualHostNameToFolderMapping` aufrufen lässt, ist **ungeprüft**. Mac: `IAppleWKWebViewPlatformHandle`; ein Schema lässt sich dort nach dem Erzeugen nicht mehr anmelden |

### 3.2 Auslieferung der Oberfläche

Der Browser im Fenster braucht `index.html`, CSS, JavaScript-Module, Schriften und die MP3-Dateien über Adressen.
Für den Player sind Teilabrufe nötig („gib mir die Bytes ab Stelle X“), sonst lässt sich nicht spulen.

Die Hülle bekommt dafür eine Schnittstelle **Inhaltsquelle** mit bis zu drei Umsetzungen:

| Umsetzung | System | Port | Stand |
|---|---|---|---|
| Lokaler Server | Mac, und Windows, falls die zweite Zeile nicht trägt | ja, nur `127.0.0.1` | geht sofort |
| Ordnerzuordnung von WebView2 über das Original-Handle | Windows | nein | **ungeprüft**, Vorversuch |
| Eigenes Schema | beide | nein | sobald Avalonia PR #99 ausliefert (Schritt 10) |

**Regeln für den lokalen Server:**

- Er bindet nur an `127.0.0.1` mit zufälligem Port.
- Er startet erst, wenn das Fenster zum ersten Mal geöffnet wird. Eine App, die nur im Hintergrund läuft (Autostart,
  Fenster nie geöffnet), öffnet keinen Port. Danach läuft er bis zum Beenden, damit eine Folge weiterspielt, wenn
  das Fenster versteckt ist (wie heute).
- Er kennt nur `GET` und `HEAD` und liefert ausschließlich Dateien aus `wwwroot` und aus dem Medienordner (unter
  `/media/`), ohne Verzeichnislisten. Pfade werden wie heute in `MediaUrl` geprüft (kein `..`, nichts Absolutes).
- Jeder Abruf braucht ein Zufallskennzeichen, das beim Start erzeugt wird. Die Hülle lädt die Startseite mit dem
  Kennzeichen in der Adresse; der Server setzt es als Cookie (`HttpOnly`, `SameSite=Strict`) und verlangt es danach
  bei jedem Abruf. Der `Host`-Kopf muss genau `127.0.0.1:<Port>` sein.
- Die Bridge läuft nie über den Server, sondern über den Nachrichtenkanal des WebView. Der Server kann nichts
  auslösen und gibt keine Schlüssel, Einstellungen oder Datenbankinhalte heraus.
- Umsetzung: Kestrel mit der Auslieferung statischer Dateien aus ASP.NET Core (Teilabrufe eingebaut, erprobt).
  Preis: das Paket wächst um die ASP.NET-Laufzeit (Größe **ungeprüft**, Vorversuch). Ausweg: ein eigener
  Kleinst-Server; davon rate ich ab, weil selbst geschriebener HTTP-Code an dieser Stelle ein Sicherheitsrisiko ist.

Der Satz „kein lauschender Port“ in `README.md` und in der Constitution (Prinzip IV) wird in Schritt 5 angepasst:
„kein von außen erreichbarer Port; auf dem Mac ein Port nur auf dem eigenen Rechner für die Anzeige“.

### 3.3 Ersatz für die Herkunftsprüfung

Weil eine Nachricht ihre Herkunft nicht mehr mitbringt:

- Der Hauptrahmen darf nur die eigene Adresse laden. Jede andere Navigation wird abgebrochen und, falls Weblink, im
  Standardbrowser geöffnet (`NavigationStarted`, `NewWindowRequested`).
- Die CSP `default-src 'self'` bleibt; sie verhindert eingebettete fremde Rahmen und fremde Skripte.
- Geheimnisse gehen weiterhin nie über die Bridge zurück an die Oberfläche (`secrets.status` liefert nur ja/nein).

### 3.4 Was MCACC vormacht

Gelesen im Repository `BenjaminBiber/MCACC` (Avalonia 12.1.3, .NET 10; Projekte `Mcacc.Core`, `Mcacc.Platform`,
`Mcacc.App`):

| Aufgabe | Lösung in MCACC | Für Mitschnitt |
|---|---|---|
| Einstieg | `Program.cs`: `SingleInstance.Acquire()`, dann `BuildAvaloniaApp().With(MacOSPlatformOptions{ShowInDock…}).StartWithClassicDesktopLifetime` | übernehmen; davor `VelopackApp.Build().Run()` |
| Im Hintergrund weiterlaufen | `App.axaml.cs`: `ShutdownMode.OnExplicitShutdown`; bei verstecktem Start bekommt die Lebensdauer kein Hauptfenster | übernehmen |
| Fenster zeigen/verstecken | `Services/DesktopAppLifetime.cs`: `Show`/`Hide` und Dock-Symbol im Gleichschritt | übernehmen |
| Dock-Symbol | `Platform/MacOS/MacDockIcon.cs`: Aktivierungsrichtlinie über die Objective-C-Laufzeit | übernehmen |
| Klick auf Dock, erneuter Start (Mac) | `IActivatableLifetime`, `ActivationKind.Reopen` | übernehmen |
| Tray/Menüleiste | `Tray/TrayController.cs`: Avalonia `TrayIcon` mit `NativeMenu`; Mac: Vorlagen-Symbol, Klick öffnet immer das Menü; Windows: Linksklick öffnet das Fenster | übernehmen; Menüpunkte wie heute |
| Single-Instance | `SingleInstance.cs`: Windows Mutex, Mac Sperrdatei; Aktivierung über Pipe mit kurzem Namen | Kern-Klasse daran angleichen |
| Autostart | `Platform/MacOS/MacLoginItem.cs`, `LaunchAgentPlist.cs` (plist in `~/Library/LaunchAgents`, `RunAtLoad`, `LimitLoadToSessionType` Aqua); `Services/LoginItemSync.cs` lässt den Eintrag in Debug-Builds und aus flüchtigen Pfaden in Ruhe | übernehmen |
| Mac-Bündel | `scripts/build-macos.sh`, `build/macos/Info.plist.template`: `dotnet publish`, `.app` bauen, `codesign --sign -` | als Vorstufe für `vpk pack` |
| Release | `.github/workflows/release.yml`: Jobs Version → Windows → macOS → Release | Aufbau übernehmen |

Unterschiede: MCACC liefert DMG und Inno-Setup-Installer ohne Selbst-Update; Mitschnitt bleibt bei Velopack. MCACC
liest den Schlüsselbund nur (über `/usr/bin/security`); Mitschnitt muss auch schreiben. MCACC hat kein WebView.

## 4. Zielarchitektur

### 4.1 Projektschnitt

```text
src/
├── Mitschnitt.Core/          net10.0 – Fachlogik wie heute, portabel gemacht (Schritt 1)
├── Mitschnitt.Host/          net10.0 – NEU: alles Plattformneutrale, das heute in Mitschnitt.App liegt
│   ├── Hosting/              Pipeline-, Scheduler-, BriefRefresh-HostedService, PipelineServices
│   ├── Handlers/             alle Bridge-Handler
│   ├── Events/               RunEventForwarder, UsageEventForwarder gegen IUiEvents
│   ├── Content/              Inhaltsquelle: Schnittstelle und lokaler Server
│   ├── Composition/          DI-Verdrahtung aus Program.cs als eine Erweiterungsmethode
│   └── Abstractions/         IFolderPicker, IFileRevealer, ILoginItem, ISystemVoice, IUiEvents, IDockIcon
├── Mitschnitt.Platform/      NEU: alle Betriebssystem-Zugriffe, Ordner Windows/ und MacOS/
│                             Ziel net10.0-windows10.0.19041.0 beim Bau unter Windows (wegen der WinRT-Stimme),
│                             sonst net10.0; Windows/ wird nur im Windows-Ziel übersetzt
├── Mitschnitt.Desktop/       NEU: Avalonia-Hülle, AssemblyName „Mitschnitt“
│   ├── Program.cs            Velopack, Single-Instance, Host, Avalonia
│   ├── App.axaml(.cs)        Lebenszyklus nach MCACC
│   ├── Shell/                MainWindow (ein NativeWebView), WebViewBridge, Fehlerseite
│   ├── Services/             DesktopAppLifetime, LoginItemSync, Ordnerdialog
│   ├── Tray/                 Menümodell und Steuerung
│   └── Assets/               app.ico, app.icns, Symbole für Tray und Menüleiste
└── Mitschnitt.App/           WPF – bleibt bis Schritt 9; enthält bis dahin wwwroot und die JS-Tests

tests/
├── Mitschnitt.Core.Tests/    läuft auf beiden Systemen
└── Mitschnitt.Host.Tests/    NEU: Zusammenbau der Dienste, Inhaltsquelle, Handler mit Attrappen
```

`wwwroot` liegt bis Schritt 9 weiter unter `src/Mitschnitt.App/Web/wwwroot` und wird von `Mitschnitt.Desktop` per
Verweis in die Ausgabe kopiert: eine Quelle, keine Kopie. In Schritt 9 zieht der Ordner nach `Mitschnitt.Desktop`.

Regeln: `Core` kennt weder Avalonia noch ein Betriebssystem. `Host` kennt kein Avalonia und kein WPF. Nur `Platform`
fasst Registry, P/Invoke und Systemprogramme an. Die Hülle enthält keine Fachlogik.

### 4.2 Ein Prozess, sein Lebenslauf

```text
 Start (Doppelklick · Autostart mit --background · zweiter Start)
   │
   ├─ VelopackApp.Build().Run()                         (Update-Hooks, zuerst)
   ├─ SingleInstance: läuft schon eine? → „show“ bzw. „run-now“ hinschicken, enden
   ├─ AppPaths, NewsPlug-Übernahme, Serilog
   ├─ Generic Host starten: Pipeline · Scheduler · Steckbriefe · BridgeDispatcher      (wie heute)
   └─ Avalonia starten
        ├─ Symbol in Infobereich bzw. Menüleiste (immer)
        ├─ Fenster zeigen – außer bei --background
        │     └─ beim ersten Zeigen: Inhaltsquelle starten, WebView laden
        └─ Fenster schließen = verstecken; „Beenden“ nur über das Symbol-Menü
```

- **Threads:** Läufe und Steckbriefe bleiben auf Hintergrund-Threads. Ereignisse an die Oberfläche gehen über
  `Dispatcher.UIThread.Post` an das WebView, wie heute über den WPF-Dispatcher.
- **Verstecktes Fenster:** Das WebView bleibt bestehen; eine laufende Folge spielt weiter. Ereignisse ohne je
  geöffnetes Fenster werden verworfen, wie heute.
- **Single-Instance:** Windows Mutex mit dem heutigen Namen, Mac Sperrdatei im Datenordner. Die Pipe bekommt einen
  kurzen Namen (Hash aus Nutzer und Datenordner), damit der Socket-Pfad auf dem Mac unter 104 Zeichen bleibt. Die
  Befehle `show` und `run-now` bleiben.
- **Mac ohne Fenster:** Dock-Symbol aus, nur das Symbol in der Menüleiste. Ein Klick darauf öffnet auf dem Mac immer
  das Menü; „Öffnen“ steht deshalb oben.
- **Tray-Menü:** dieselben Punkte wie heute (`ui-contract.md` › Tray): Öffnen, Folge jetzt erzeugen, Letzte Folge
  abspielen, Mitschnitt aktiv, Nach Updates suchen, Beenden mit Rückfrage bei aktivem Lauf. Tooltip und Symbolzustand
  kommen weiter aus `TrayPresenter` im Kern.
- **Updates:** unverändert, weil es nur einen Prozess gibt.

### 4.3 Die Bridge in der neuen Hülle

- **Format:** unverändert nach `contracts/webview-bridge.md`.
- **Web → Host:** `bridge.js` bekommt einen zweiten Transport. Er nutzt `invokeCSharpAction(JSON)`. Die Auswahl
  geschieht beim Start: Gibt es `window.chrome.webview`, bleibt der heutige Transport (WPF); sonst der neue.
  Die Avalonia-Hülle unter Windows hat ebenfalls `window.chrome.webview`, antwortet aber über die Empfangsfunktion;
  mit WebView2 empfängt `bridge.js` deshalb auf beiden Wegen (Befund beim Test unter Windows, 14.12.2026).
- **Host → Web:** Die Hülle ruft über `InvokeScript` eine feste Empfangsfunktion der Oberfläche auf und übergibt die
  Nachricht als JSON-Text. Zeichen werden sicher kodiert; die Nachricht wird nie als Skript zusammengesetzt.
- **Verarbeitung:** `WebViewBridge` reicht den Text an den bestehenden `BridgeDispatcher` und schickt die Antwort
  zurück – dieselbe Arbeit wie heute `WebViewHost.OnWebMessageReceived`.
- **Größe:** Eine Folge mit Skript ist rund 100 KB groß. Ob beide Richtungen das auf beiden Systemen tragen, prüft
  der Vorversuch; Ausweg wäre Stückelung im Transport.

### 4.4 Audio

- Der Player bleibt `<audio>` in der Oberfläche; `player.js` und `cassette.js` bleiben unverändert.
- Die Audio-Adresse kommt weiter vom Host (`episodes.get` › `audioUrl`). Mit lokalem Server zeigt sie auf
  `/media/…` derselben Herkunft, mit Ordnerzuordnung weiter auf `https://media.mitschnitt.invalid/…`. Dafür wird
  `MediaUrl` von der festen Adresse auf eine beim Start gesetzte Basis umgestellt; `episode-format.js` lässt beide
  Formen zu.
- **Zu prüfen:** WKWebView kann Abspielen ohne Nutzeraktion sperren. Betroffen wäre „Letzte Folge abspielen“ aus dem
  Menü, das die Wiedergabe ohne Klick in der Seite startet. Ausweg: Die Folge wird geöffnet und der Nutzer drückt
  selbst auf Abspielen.

### 4.5 Was „1:1“ konkret heißt und wie es geprüft wird

- Dieselben Dateien werden ausgeliefert; es gibt keine zweite Fassung der Oberfläche und keine Weichen im CSS.
- Unter Windows bleibt die Darstellung dieselbe wie heute, weil weiter WebView2 rendert.
- Auf dem Mac rendert WebKit. Gefährdet sind Stellen, an denen sich Chromium und WebKit unterscheiden können:
  Schriftbreiten der variablen Archivo (`font-stretch` 66–108 %), Kontur der Bandnummer (`-webkit-text-stroke`),
  `text-wrap: balance`, Silbentrennung, die 16 Keyframe-Animationen und die Bewegung in `archive-motion.js`,
  Rollbalken, Fokusrahmen, Formularfelder.
- **Abnahme:** Für jeden der 8 Bereiche, die Ersteinrichtung und jeden Dialog wird ein Bildschirmfoto aus der
  WPF-App (Windows) neben eines aus der neuen Hülle (Mac und Windows) gelegt, bei gleicher Fenstergröße und
  gleichem Datenstand. Abweichungen werden in der Oberfläche so behoben, dass beide Systeme gleich aussehen (z. B.
  eine fehlende Eigenschaft durch eine gleichwertige ersetzen), nie durch eine Mac-Sonderfassung.

## 5. Windows-Komponente → Ersatz auf dem Mac

Aufwand: klein (bis 1 Tag), mittel (2–4 Tage), groß (mehr).

| Heute (Windows) | Künftig Windows | Künftig macOS | Aufwand | Risiko |
|---|---|---|---|---|
| WPF-Fenster, `App.xaml` | Avalonia-Fenster nach MCACC | dasselbe, App-Menü mit Bearbeiten-Kürzeln | mittel | mittel: Kürzel und Fokus im WebView |
| WebView2 direkt | WebView2 über Avalonia | WKWebView über Avalonia | mittel | **hoch**: Darstellung gleich? (4.5) |
| Virtuelle Hosts | Ordnerzuordnung über das Handle (ungeprüft), sonst lokaler Server | lokaler Server, später eigenes Schema | mittel | mittel: Abschnitt 3.2 |
| Herkunftsprüfung der Nachricht | Navigationssperre + CSP | dasselbe | klein | mittel: schwächer als heute |
| Bridge-Transport `chrome.webview` | neuer Transport | derselbe | klein | gering; große Nachrichten prüfen |
| Weblinks im Browser | `NewWindowRequested` → Standardbrowser | dasselbe | klein | gering |
| Tray (`H.NotifyIcon.Wpf`) | Avalonia `TrayIcon`, Linksklick öffnet | Menüleisten-Symbol als Vorlagenbild | klein (Muster aus MCACC) | gering; vier Symbolzustände prüfen |
| Benachrichtigung (Sprechblase mit Klick-Ziel) | Windows-Toast, bevorzugt über `Avalonia.Labs.Notifications` (dort „unstable“, **ungeprüft**) | `osascript display notification` (ohne Klick-Ziel, erscheint unter „Skripteditor“), dazu die Meldung in der Statuszeile (F4) | klein | gering |
| `DpapiSecretStore` | **unverändert** | Schlüsselbund, ein Eintrag mit allen Schlüsseln als JSON. Stufe 1 über `/usr/bin/security` wie MCACC, Wert über die Standardeingabe statt als Argument (**ungeprüft**); Ausweg `Security.framework` per P/Invoke | mittel | mittel, siehe Anmerkung |
| `RegistryRunKeyStore` | unverändert hinter `ILoginItem` | LaunchAgent-plist wie MCACC | klein | gering: macOS meldet einmal „Hintergrundobjekt hinzugefügt“ |
| `PowerEvents` | unverändert | zunächst leer: der Zeitplan prüft jede Minute und holt nach | klein | gering: bis 1 Minute Verzögerung nach dem Aufwachen |
| `WindowsSpeechSynthesizer` | unverändert | keine Ersatzstimme (F2); `SpeechStep` kennt den Fall (Folge ohne Audio, Skript als Text). Die Oberfläche blendet die Wahl der Ersatzstimme auf dem Mac aus | klein | gering |
| `MediaFoundationAudioEncoder` | unverändert | nicht nötig (nur die Ersatzstimme braucht ihn) | – | – |
| Ordnerdialog | `StorageProvider.OpenFolderPickerAsync` | dasselbe | klein | gering |
| `explorer.exe /select` | unverändert hinter `IFileRevealer` | `open -R` | klein | gering |
| `System.Windows.MessageBox` | Avalonia-Dialog bzw. Dialog der Oberfläche | dasselbe | klein | gering |
| `UpdateService` (Velopack) | unverändert, Kanal `win` | derselbe Code, Kanal `osx-arm64` | klein | mittel: unsigniert nicht offiziell unterstützt |
| WebView2-Runtime als Voraussetzung | bleibt (`--framework webview2`) | entfällt, WKWebView gehört zu macOS | – | – |
| `app.manifest`, `*.ico` | bleiben | `Info.plist`, `app.icns`, Vorlagenbild für die Menüleiste | klein | gering |
| `SingleInstance` | Mutex wie heute | Sperrdatei, Pipe mit kurzem Namen | klein | gering |
| `ClaudeExecutableLocator` | unverändert | `claude` in `PATH`, `~/.local/bin`, `~/.claude/local`, `/opt/homebrew/bin`, `/usr/local/bin`; dazu einmal `$SHELL -lc 'command -v claude'` | klein | mittel: bei Start über den LaunchAgent fehlt der `PATH` der Shell; der `claude`-Kindprozess bekommt ihn ausdrücklich mit (nötig, wenn `claude` über npm installiert ist) |
| `EpisodeExporter`-Dateiname | feste Liste verbotener Zeichen (die von Windows) auf beiden Systemen | dieselbe | klein | gering |
| Projektordner lesen | unverändert | unverändert; macOS fragt bei Dokumente/Schreibtisch/Downloads nach Erlaubnis | – | mittel: ohne Developer-ID nach jedem Update erneut |

**Anmerkung zum Schlüsselbund:** Ein über `security` angelegter Eintrag ist für alle Programme des angemeldeten
Nutzers lesbar. Das entspricht dem heutigen Schutz unter Windows (DPAPI `CurrentUser` schützt vor anderen Nutzern,
nicht vor Programmen desselben Nutzers) und vermeidet, dass macOS bei einer unsignierten App nach jedem Update neu
fragt. Mit Developer-ID lohnt später der strengere Weg über `Security.framework`.

## 6. Die WPF-App und bestehende Installationen

**Empfehlung: ablösen.** Die WPF-App bleibt bis zum Gleichstand im Repository, wird in jedem Schritt mitgebaut und
weiter ausgeliefert. Umgestellt wird erst, wenn die Avalonia-Hülle unter Windows die Prüfszenarien V1–V19 aus
`quickstart.md` besteht. Zwei Hüllen dauerhaft zu pflegen lohnt nicht.

Weil beide Hüllen dieselbe `wwwroot` zeigen, kann die Oberfläche in der Übergangszeit normal weiterentwickelt
werden; neue Funktionen erscheinen in beiden.

Was für bestehende Installationen gleich bleibt:

| Punkt | Festlegung |
|---|---|
| Updates | Paket-ID `Mitschnitt`, Kanal `win` (heutiger Standard, `release.yml` gibt keinen an), `Mitschnitt.exe`, Repository `BenjaminBiber/Mitschnitt`. Die neue Hülle kommt als gewöhnliches Update |
| Daten | `AppPaths` unverändert: `%AppData%\Mitschnitt` mit `mitschnitt.db`, `settings.json`, `media\`, `work\`, `logs\`; `AdoptLegacy` bleibt |
| Schlüssel | `DpapiSecretProtector` nur verschoben; Entropie `NewsPlug.secrets.v1`, Bereich `CurrentUser`, Datei `secrets.dat` unverändert. Ein neuer Test (nur Windows) entschlüsselt eine mit heutigem Code erzeugte Datei und schlägt fehl, sobald jemand die Entropie ändert |
| Autostart | Eintrag „Mitschnitt“ mit `--background` bleibt gültig; `AutostartService.Apply` korrigiert den Pfad wie heute; `LegacyEntryName` bleibt |
| Einstellungen | kein Schemawechsel; der Wert `windows` für die Ersatzstimme bleibt, nur die Beschriftung richtet sich nach dem System |
| Kommandozeile | `--background`, `--run-now`, Velopack-Schalter bleiben |
| WebView-Daten | Ordner `%AppData%\Mitschnitt\webview` wird weiterverwendet, soweit Avalonia den Datenordner einstellen lässt; sonst entsteht er neu. Die Oberfläche speichert dort nichts |

Rückweg: `release.yml` wieder auf `Mitschnitt.App` zeigen lassen. Die Daten sind in beide Richtungen verträglich,
weil kein Schritt ein Datenformat ändert.

## 7. Release-Pipeline

### 7.1 `build.yml`

Matrix `windows-latest` und `macos-latest` (arm64): `dotnet build`, `dotnet test`, `node --test` auf beiden; unter
Windows zusätzlich die WPF-App. Der Mac-Lauf verhindert, dass Windows-Annahmen zurückkehren.

### 7.2 `release.yml`

Auslöser bleibt: `<Version>` in `Directory.Build.props` steigt auf `main`. Vier Jobs nach dem Aufbau von MCACC:

1. **`prepare`** (ubuntu): Version lesen, Tag prüfen, Release-Notes aus `CHANGELOG.md` schneiden (die vorhandene
   PowerShell-Logik; `pwsh` gibt es auf allen Runnern).
2. **`windows`** (`windows-latest`): `dotnet publish -r win-x64 --self-contained`,
   `vpk download github --channel win`, `vpk pack --packId Mitschnitt --mainExe Mitschnitt.exe --framework webview2
   --icon app.ico --channel win` – wie heute.
3. **`macos`** (`macos-latest`): `dotnet publish -r osx-arm64 --self-contained`, Bündel bauen und ad hoc signieren
   (Skript nach `scripts/build-macos.sh` aus MCACC), `vpk download github --channel osx-arm64`,
   `vpk pack --mainExe Mitschnitt --icon app.icns --channel osx-arm64` mit dem fertigen Bündel. Ergebnis: `.pkg` und
   portables `.zip`. macOS-Pakete lassen sich laut Velopack nur auf macOS bauen.
4. **`publish`**: sammelt die Artefakte und veröffentlicht alles in einem Release (`vpk upload github --merge`),
   erst wenn beide Systeme gebaut sind.

Intel-Macs werden nicht bedient (F3). Bis Schritt 8
veröffentlicht der Windows-Job weiter `src/Mitschnitt.App`.

### 7.3 Mit und ohne Apple-Developer-Konto

| | Ohne Konto (wie MCACC heute) | Mit Konto (99 US-$ im Jahr, Betrag ungeprüft) |
|---|---|---|
| Signatur | ad hoc (`codesign --sign -`) | Developer-ID „Application“ und „Installer“, Notarisierung (`--signAppIdentity`, `--signInstallIdentity`, `--notaryProfile`) |
| Erste Installation | portables `.zip`; Freigabe über Systemeinstellungen › Datenschutz & Sicherheit oder `xattr -dr com.apple.quarantine` | `.pkg` per Doppelklick |
| Selbst-Update | voraussichtlich ja, weil der Updater keine Quarantäne setzt (**ungeprüft**; Velopack nennt Signierung als Voraussetzung) | unterstützt |
| Ordnerzugriff | nach jedem Update erneute Frage | bleibt erhalten |
| Benachrichtigung | `osascript`, ohne Klick-Ziel | Systemmitteilung mit Klick-Ziel möglich |
| CI | keine Geheimnisse | Secrets für Zertifikate und Notarisierung, temporärer Schlüsselbund im Job |

Entschieden ist die linke Spalte (F1). Die Signier-Schritte laufen nur, wenn die Secrets gesetzt sind; ein späterer
Wechsel braucht keine Codeänderung.

## 8. Umsetzung in Schritten

Jeder Schritt ist einzeln lieferbar. Nach jedem Schritt gilt unter Windows: `dotnet build Mitschnitt.slnx`,
`dotnet test` und `node --test` laufen durch, und die WPF-App besteht die Kurzprüfung (Start, Fenster, Folge
abspielen und spulen, Einstellungen speichern, „Folge jetzt erzeugen“ startet). Dokumente unter
`specs/001-desktop-app/` werden im selben Commit angepasst.

### Schritt 0 – Vorversuch (Wegwerf-Code, nicht im Hauptzweig)

- **Ziel:** die ungeprüften Annahmen klären, vor jedem Umbau.
- **Inhalt:** kleinste Avalonia-App mit WebView auf Mac und Windows, die die echte `wwwroot` über einen lokalen
  Server lädt und eine echte Folge abspielt; Antworten der Bridge aus einer Attrappe mit einer Kopie echter Daten.
- **Abnahme:** Ergebnis als Abschnitt „Ergebnis Vorversuch“ in dieser Datei, zu:
  1. **Darstellung:** Bildvergleich aller Bereiche zwischen WPF/WebView2 und Mac/WKWebView (4.5); Liste der
     Abweichungen mit Einschätzung, ob sie in der Oberfläche behebbar sind.
  2. ES-Module, Schriften und CSP laden; Spulen im Player; Abspielen ohne Klick in der Seite.
  3. Nachrichten in beide Richtungen, auch 100 KB und mit Sonderzeichen.
  4. Kopieren/Einfügen/Alles auswählen in Eingabefeldern auf dem Mac; Fokus nach Zeigen des Fensters.
  5. Verstecktes Fenster: Wiedergabe läuft weiter, Animationen stören nicht, Speicherverbrauch im Leerlauf.
  6. Windows: Ordnerzuordnung über das WebView2-Handle möglich? WebView-Datenordner einstellbar?
  7. Paketgröße mit Kestrel; Stand von Avalonia PR #99.
  8. Velopack: ad hoc signiertes Bündel installieren und auf eine zweite Version aktualisieren.
  9. `security` nimmt einen Wert über die Standardeingabe; Lesen ohne Rückfrage nach einem Neubau.
  10. Windows-Toast mit Klick-Ziel; wechselnde Symbole in Tray und Menüleiste.
- **Test:** von Hand auf beiden Systemen.
- **Abbruchkriterium:** Lässt sich die Darstellung auf WKWebView nicht mit vertretbaren Eingriffen angleichen, wird
  vor Schritt 2 neu entschieden. Ausweg wäre ein mitgeliefertes Chromium (OutSystems-WebView, groß), das auf beiden
  Systemen gleich rendert.

### Schritt 1 – Kern portabel machen

- **Dateien:** `Core/Claude/ClaudeExecutableLocator.cs`, `Core/Delivery/EpisodeExporter.cs`,
  `Core/Hosting/SingleInstance.cs`, `Core/Hosting/AppPaths.cs` (Kommentare), zugehörige Tests,
  `.github/workflows/build.yml` (Matrix).
- **Abnahme:** alle Core-Tests grün auf Windows und Mac; Dateinamen und Mutex-Name unter Windows unverändert.
- **Test:** CI-Matrix.

### Schritt 2 – `Mitschnitt.Host` und `Mitschnitt.Platform` herauslösen

- **Dateien:** neu `src/Mitschnitt.Host/` (verschoben: `App/Hosting/*`, `App/Web/Handlers/*`, die beiden Forwarder,
  `AppVersion.cs`, die Verdrahtung aus `Program.cs`); neu `src/Mitschnitt.Platform/Windows/` (verschoben:
  `App/Platform/*`, `Updates/UpdateService.cs`); Schnittstellen `IFolderPicker`, `IFileRevealer`, `ILoginItem`,
  `ISystemVoice`, `IUiEvents`; `Core/Hosting/AutostartService.cs`, `Core/Speech/ISpeechVoices.cs`; neu
  `tests/Mitschnitt.Host.Tests/`; `Mitschnitt.slnx`; DPAPI-Entropie-Test.
- **Inhalt:** reines Verschieben und Umbenennen. Die vier Windows-gebundenen Handler nutzen Schnittstellen. Die
  WPF-App ruft die Verdrahtung auf und meldet ihre Windows-Dienste an.
- **Abnahme:** WPF-App verhält sich wie vorher; `Mitschnitt.Host` baut auf dem Mac und enthält keinen Verweis auf
  `System.Windows`, `Microsoft.Win32` oder `Windows.*`; ein Test baut den Dienst-Container mit Attrappen zusammen und
  findet jeden Bridge-Typ aus `webview-bridge.md`.
- **Test:** Host-Tests auf beiden Systemen, Kurzprüfung unter Windows.

### Schritt 3 – Oberfläche von der Hülle lösen

- **Dateien:** `wwwroot/js/bridge.js` (zweiter Transport, Auswahl beim Start), `js/episode-format.js`,
  `js/player.js`, `js/views/settings.js`, `js/views/onboarding.js`, `js/settings-form.js`,
  `js/onboarding-format.js`, zugehörige `tests/*.test.mjs`; `Core/Bridge/BridgeOrigins.cs`,
  `Core/Episodes/MediaUrl.cs` (Adressen aus einer beim Start gesetzten Basis); `Host/Handlers/AppVersionHandler.cs`
  (zusätzlich `platform`); `contracts/webview-bridge.md`.
- **Inhalt:** Keine sichtbare Änderung unter Windows. Die WPF-App setzt als Basis die heutigen Adressen.
- **Abnahme:** WPF-App sieht aus und verhält sich wie vorher; die JS-Tests decken beide Transporte und beide
  Adressformen ab.
- **Test:** `node --test`, Core-Tests für `MediaUrl` und `BridgeOrigins`, Kurzprüfung unter Windows.

### Schritt 4 – Inhaltsquelle

- **Dateien:** `Host/Content/*` (Schnittstelle, lokaler Server nach 3.2), Tests in `Mitschnitt.Host.Tests`.
- **Inhalt:** nur Bibliothek und Tests; noch von niemandem benutzt.
- **Abnahme:** Tests für Teilabrufe (206 mit `Content-Range`, offenes Ende, 416), richtige Inhaltstypen für
  `.js`, `.css`, `.woff2`, `.mp3`, `.svg`; Ablehnung ohne Kennzeichen, mit falschem `Host`-Kopf, bei `POST`, bei
  Pfaden mit `..`; nichts außerhalb der beiden Ordner erreichbar; Bindung nur an `127.0.0.1`.
- **Test:** Host-Tests auf beiden Systemen gegen den echten Server.

### Schritt 5 – Avalonia-Hülle

- **Dateien:** neu `src/Mitschnitt.Desktop/` (Einstieg, `App.axaml`, `MainWindow`, `WebViewBridge`,
  `DesktopAppLifetime`, `Tray/*`, Ordnerdialog, Fehlerseite), `Directory.Packages.props` (Avalonia, WebView),
  `THIRD-PARTY-NOTICES.md`, `README.md` und Constitution (Satz zum Port); aus MCACC die Muster aus 3.4.
- **Inhalt:** Start, Single-Instance, Host, Fenster mit WebView, Bridge, Navigationssperre, Weblinks im Browser,
  Tray-Menü mit allen heutigen Punkten, verstecken statt schließen, `--background`, `--run-now`, Beenden mit
  Rückfrage. Auf dem Mac vorläufig: Schlüssel in einer Datei im Datenordner (nur Entwicklungsbuilds), kein Autostart,
  keine Benachrichtigung.
- **Abnahme:** Auf dem Mac mit `dotnet run`: Ersteinrichtung durchlaufen, Claude-Konto prüfen, Quellen und Themen
  verwalten, „Folge jetzt erzeugen“ bis zur fertigen Folge mit ElevenLabs, Folge abspielen und spulen, Fenster
  schließen und über das Menü wieder öffnen, während der Lauf weiterläuft. Unter Windows startet die Hülle ebenfalls
  und zeigt dieselbe Oberfläche (noch nicht ausgeliefert). Bildvergleich nach 4.5 für alle Bereiche bestanden. WPF-
  und Avalonia-Hülle laufen nie gleichzeitig (gemeinsame Single-Instance-Sperre).
- **Test:** Prüfszenarien aus `quickstart.md` auf dem Mac, soweit sie nicht an Ersatzstimme, Autostart oder
  Benachrichtigung hängen; Tests für das Tray-Menümodell.

### Schritt 6 – Mac-Plattform

- **Dateien:** `src/Mitschnitt.Platform/MacOS/*` (Schlüsselbund, `MacLoginItem`, `LaunchAgentPlist`, `MacDockIcon`,
  `MacFileRevealer`, Benachrichtigung, `claude`-Umgebung), `Core/Claude/SystemClaudeProcessStarter.cs`
  (PATH-Ergänzung über eine Schnittstelle), `Desktop/Services/LoginItemSync`. Autostart wird zusätzlich beim
  Speichern der Einstellung angewandt (heute nur beim Start).
- **Abnahme:** Schlüssel überstehen einen Neustart und stehen nur im Schlüsselbund; nach Ab- und Anmelden läuft die
  App ohne Fenster und ohne Dock-Symbol und öffnet keinen Port; ein Termin in 5 Minuten erzeugt eine Folge ohne
  offenes Fenster; nach Zuklappen über einen Termin hinweg wird nachgeholt; `claude` wird auch beim Start über den
  LaunchAgent gefunden; Benachrichtigung erscheint; „Autostart aus“ entfernt die plist.
- **Test:** Unit-Tests für plist und Pfadsuche mit Attrappen; von Hand auf dem Mac.

### Schritt 7 – Mac-Paket und Release-Matrix

- **Dateien:** `.github/workflows/release.yml`, neu `scripts/build-macos.sh`, `build/macos/Info.plist.template`,
  `Assets/app.icns` und Menüleisten-Symbole (über `tools/icons/build-icons.mjs`), `README.md` (Installation Mac).
- **Abnahme:** Ein Probe-Release (Vorabversion oder Test-Repository) enthält Windows- und Mac-Pakete; Installation
  auf dem Mac nach Anleitung; ein zweites Probe-Release wird gefunden und installiert, ein aktiver Lauf setzt danach
  fort. Windows aktualisiert sich wie bisher (noch WPF).
- **Test:** von Hand mit zwei Versionsnummern. **Ab hier ist Mitschnitt auf dem Mac nutzbar.**

### Schritt 8 – Gleichstand unter Windows, Umstellung

- **Dateien:** `Platform/Windows` (Benachrichtigung ohne WPF-Tray), `Desktop` (Windows-Verdrahtung, Inhaltsquelle
  je nach Ergebnis des Vorversuchs), `release.yml` (Windows-Job veröffentlicht `Mitschnitt.Desktop`),
  `quickstart.md` (Spalte je System), `CHANGELOG.md`.
- **Abnahme:** V1–V19 mit der Avalonia-Hülle unter Windows bestanden. Eine bestehende Installation aktualisiert sich
  von der letzten WPF-Version; danach sind Daten, Schlüssel, Autostart und ein pausierter Lauf vorhanden bzw. setzen
  fort.
- **Test:** von Hand auf einem Windows-Rechner mit echter Installation; vorher Sicherung von `%AppData%\Mitschnitt`.

### Schritt 9 – Aufräumen

- **Dateien:** `wwwroot` und JS-Tests ziehen nach `src/Mitschnitt.Desktop/`; entfernt `src/Mitschnitt.App/`, Paket
  `H.NotifyIcon.Wpf`, der Transport `chrome.webview` in `bridge.js` (falls Windows den lokalen Server nutzt);
  angepasst `CLAUDE.md` (Befehle, Pfade), `README.md`, `specs/001-desktop-app/plan.md`, `research.md` (R11, R13),
  `ui-contract.md`, `webview-bridge.md` (Abschnitt Transport), `build.yml`.
- **Abnahme:** Die Solution baut auf beiden Systemen; keine Datei verweist mehr auf WPF oder `H.NotifyIcon`.
- **Test:** CI-Matrix, Kurzprüfung auf beiden Systemen. Erst ein Release nach Schritt 8, damit der Rückweg offen war.

### Schritt 10 (später) – eigenes Schema statt Port

Sobald Avalonia eigene Schemata ausliefert (PR #99): dritte Umsetzung der Inhaltsquelle, lokaler Server und Kestrel
entfallen, README und Constitution bekommen den alten Satz zurück. Abnahme wie Schritt 4, dazu Spulen im Player.

### Reihenfolge

Schritt 0 läuft neben 1 und 2. Die Schritte 1–4 ändern für Nutzer nichts. Schritt 6 und 7 betreffen nur den Mac,
Schritt 8 nur Windows.

## 9. Entscheidungen

Am 13.12.2026 im Gespräch beantwortet:

| Nr. | Frage | Entscheidung |
|---|---|---|
| F1 | Apple-Developer-Konto? | **Nein.** Der Mac wird ad hoc signiert ausgeliefert (7.3, linke Spalte). Die Signier-Schritte bleiben im Workflow vorbereitet, laufen aber nicht |
| F2 | Ersatzstimme auf dem Mac? | **Nein.** Auf dem Mac gibt es nur ElevenLabs; ohne Schlüssel oder bei erreichtem Limit entsteht eine Folge ohne Audio. `say` und `libmp3lame` entfallen |
| F3 | Intel-Macs? | **Nein, nur Apple Silicon** (`osx-arm64`) |
| F4 | Mac-Benachrichtigung ohne Klick-Ziel? | **In Ordnung**, dazu die Meldung in der Statuszeile |
| F5 | Bundle-Kennung `de.benjaminbiber.mitschnitt`? | **Ja** (Antwort „js“ als „ja“ gelesen) |
| F6 | Windows möglichst ohne Port? | **Ja**, falls der Vorversuch die Ordnerzuordnung über das WebView2-Handle bestätigt; sonst lokaler Server wie auf dem Mac |
| F7 | Code aus MCACC kopieren oder gemeinsames Paket? | **Kopieren** (freigestellt) |

Offen bleibt nur, was der Vorversuch (Schritt 0) klären muss.

## 10. Risiken

| Risiko | Folge | Gegenmaßnahme |
|---|---|---|
| WKWebView stellt Teile anders dar als WebView2 | „1:1“ auf dem Mac verfehlt | Bildvergleich im Vorversuch vor jedem Umbau; Abweichungen in der gemeinsamen Oberfläche beheben; Abbruchkriterium mit Ausweg |
| Lokaler Server | Angriffsfläche für andere Programme auf dem Rechner; Abweichung vom Grundsatz | nur Loopback, Zufallsport und -kennzeichen, `Host`-Prüfung, nur statische Dateien, startet erst mit dem Fenster; Kestrel statt Eigenbau; Rückbau in Schritt 10 |
| Nachrichten ohne Herkunftsangabe | Bridge schwächer geschützt als heute | Navigationssperre, CSP, Geheimnisse nie Richtung Oberfläche |
| `Avalonia.Controls.WebView` ist jung (seit März 2026 offen) | Fehler oder Brüche bei Updates | Version festschreiben; Hülle dünn halten; die Fachlogik hängt nicht daran |
| Abspielen ohne Nutzeraktion auf WKWebView gesperrt | „Letzte Folge abspielen“ aus dem Menü startet nicht | Vorversuch; Ausweg: Folge öffnen, Nutzer drückt Abspielen |
| Unsignierte Mac-App | Hürde bei der Installation, erneute Fragen zum Ordnerzugriff nach Updates, Velopack-Update nicht offiziell unterstützt | Anleitung wie bei MCACC, Probe-Update im Vorversuch, Developer-ID als vorbereiteter Ausweg; Rückfallebene DMG ohne Selbst-Update |
| Start über LaunchAgent ohne `PATH` | `claude` oder `node` fehlen nur bei Hintergrundläufen | Pfadsuche plus `PATH` der Anmelde-Shell; Abnahme in Schritt 6 nach Neuanmeldung |
| macOS-Zugriffsschutz für Dokumente/Schreibtisch | Steckbriefe scheitern im Hintergrund | Fehler als Projektstatus `FAILED` mit verständlichem Hinweis |
| Umstieg bestehender Windows-Installationen | Datenverlust, unlesbare Schlüssel | Datenordner, Entropie, Dateinamen unverändert; Entropie-Test; ein Release Vorlauf mit Rückweg |
| Paket wächst durch Avalonia und Kestrel | längere Downloads und Updates | Größe im Vorversuch messen; Delta-Pakete von Velopack |
| Zwei Systeme verdoppeln den Prüfaufwand | Fehler bleiben auf einem System unbemerkt | CI-Matrix, `quickstart.md` mit Spalte je System, Bildvergleich bei Änderungen an der Oberfläche |

## 11. Quellen

- MCACC: <https://github.com/BenjaminBiber/MCACC> (gelesen: `Program.cs`, `App.axaml.cs`, `SingleInstance.cs`,
  `Services/DesktopAppLifetime.cs`, `Services/LoginItemSync.cs`, `Tray/TrayController.cs`,
  `Platform/MacOS/MacLoginItem.cs`, `LaunchAgentPlist.cs`, `MacDockIcon.cs`, `scripts/build-macos.sh`,
  `build/macos/Info.plist.template`, `.github/workflows/release.yml`, `Directory.Packages.props`)
- Avalonia: <https://github.com/AvaloniaUI/Avalonia/releases/tag/12.2.1>,
  <https://docs.avaloniaui.net/docs/reference/controls/tray-icon>,
  <https://docs.avaloniaui.net/docs/platform-specific-guides/macos>,
  <https://docs.avaloniaui.net/docs/services/activatable-lifetime>
- Avalonia-WebView: <https://github.com/AvaloniaUI/Avalonia.Controls.WebView> (Issues #39, #53, #57, PR #99;
  gelesen `IWebViewAdapter.cs`, `Macios/MaciosWebViewAdapter.cs`, `Win/WebView2/*`),
  <https://docs.avaloniaui.net/controls/web/nativewebview>
- Photino (verworfen): <https://github.com/tryphotino/photino.NET> (Issue #93),
  <https://github.com/tryphotino/photino.Native> (Issue #173)
- Velopack: <https://github.com/velopack/velopack/tree/develop/samples/CSharpAvalonia>,
  <https://docs.velopack.io/packaging/operating-systems/macos>, <https://docs.velopack.io/packaging/signing>,
  <https://docs.velopack.io/packaging/channels>, <https://docs.velopack.io/packaging/cross-compiling>
- GitHub-Runner: <https://docs.github.com/en/actions/reference/runners/github-hosted-runners>
- Nicht an einer Seite bestätigt und deshalb im Vorversuch zu prüfen: Darstellungsgleichheit von WKWebView und
  WebView2 für diese Oberfläche, Ordnerzuordnung über das WebView2-Handle, Abspielen ohne Nutzeraktion, Verhalten
  von Schlüsselbund und Zugriffsschutz bei unsignierten Programmen, `security` mit Standardeingabe, Selbst-Update
  eines ad hoc signierten Bündels, Windows-Toast über `Avalonia.Labs.Notifications`, Paketgröße mit Kestrel, Preis
  des Developer-Programms.

## 12. Ergebnis Vorversuch (Mac-Teil, 13.12.2026)

Durchgeführt auf einem Mac mit Apple Silicon (macOS 26.6, .NET SDK 10.0.404) mit Wegwerf-Code außerhalb des
Repositories: Avalonia 12.2.1, `Avalonia.Controls.WebView` 12.1.2, Kestrel, Velopack 1.2.161. Die Hülle lud die
**unveränderte** `wwwroot` aus dem Repository; der Kern und die Bridge-Handler waren die echten, die Daten erfundene
Beispielfolgen. Am Repository wurde nichts geändert. **Die Windows-Punkte sind offen**, weil kein Windows-Rechner
zur Verfügung stand.

### 12.1 Übersicht

| Nr. | Prüfpunkt | Ergebnis |
|---|---|---|
| – | Kern, Hintergrunddienste (`Hosting/*`) und 48 der 51 Handler auf dem Mac übersetzen | **bestanden**, ohne Änderung am Code. Ersetzt wurden nur die drei Windows-Handler (zwei Ordnerdialoge, Stimmenliste) und die Plattformdienste |
| 1 | Darstellung WKWebView gegen Chromium | **weitgehend gleich, nicht pixelgleich**; Einzelheiten in 12.2 |
| 2 | ES-Module, Schriften, CSP über den lokalen Server | **bestanden**: alle Dateien geladen, Archivo und Material Icons aktiv, CSP unverändert |
| 2 | Player: Laden, Spulen, Tempo | **bestanden**: Teilabrufe (206) kommen an, Sprung auf eine Stelle, Tempo 0,75 und 2 mit erhaltener Tonhöhe |
| 2 | Abspielen ohne Klick in der Seite | **bestanden**: `play()` aus dem Host heraus wird nicht abgelehnt – „Letzte Folge abspielen“ aus dem Menü ist möglich |
| 3 | Nachrichten in beide Richtungen | **bestanden**: Antwort mit 130 KB (Skript mit 400 Wortwechseln, Umlaute, „Anführungszeichen“, Emoji) und Anfrage mit 300 KB kommen unversehrt an |
| 4 | Kopieren/Einfügen per Tastatur, Fokus | **offen**, nur von Hand prüfbar |
| 5 | Verstecktes Fenster | **bestanden**: Wiedergabe läuft bei verstecktem Fenster mit Tempo 1,00 weiter; nach dem Zeigen ist die Seite sofort wieder da |
| 5 | Speicher im Leerlauf | rund 270 MB im Hauptprozess mit geladenem Fenster (Debug-Build; die WebKit-Prozesse kommen hinzu) |
| – | Navigationssperre | **bestanden**: `NavigationStarted` meldet jede Navigation und lässt sich abbrechen |
| – | Ordnerdialog über Avalonia | übersetzt und angebunden; Dialog selbst nicht von Hand bedient |
| – | Schutzregeln des Servers | **bestanden**: ohne Kennzeichen 403, falscher `Host`-Kopf 400, Pfad mit `..` 404; Cookie wird bei Modulen, Schriften und Audio mitgeschickt |
| 6 | Ordnerzuordnung über das WebView2-Handle, WebView-Datenordner | **offen (Windows)** |
| 7 | Paketgröße | eigenständig veröffentlicht 146 MB auf der Platte, als Velopack-Paket **62 MB**. Davon entfallen rund 23 MB (unkomprimiert) auf ASP.NET Core für den Server |
| 7 | Avalonia PR #99 (eigene Schemata) | weiterhin offen, zuletzt geändert am 19.11.2026; letzte Version des WebView ist 12.1.2 |
| 8 | Velopack ohne Developer-ID | **bestanden (lokal)**: Paket 0.0.1 entpackt, 0.0.2 gebaut, die App hat sich selbst auf 0.0.2 aktualisiert; Delta-Paket 154 KB. Nicht geprüft: derselbe Ablauf mit einer aus dem Netz geladenen Datei (Quarantäne) |
| 9 | Schlüsselbund ohne sichtbaren Wert | **bestanden**: `security -i` nimmt den Befehl samt Wert über die Standardeingabe; Lesen ohne Rückfrage |
| 10 | Windows-Toast | **offen (Windows)** |
| 10 | Symbol in der Menüleiste mit wechselnden Zuständen | übersetzt und gestartet; das Aussehen ist **von Hand zu prüfen** |

### 12.2 Darstellung im Einzelnen

Verglichen wurden 16 Ansichten (8 Bereiche, davon Einstellungen mit allen 8 Reitern, dazu eine geöffnete Folge)
bei 1100 × 750 Punkten: einmal im WKWebView der Hülle, einmal in Chromium auf demselben Mac. Das trennt den
Unterschied der Engines von dem der Betriebssysteme. **Kein Vergleich mit der WPF-App unter Windows.**

- **Zahlen:** In allen 16 Ansichten gibt es dieselben Elemente (1.403 gemessene, zwei ohne Partner). Schriftgröße,
  -stärke, -breite und Zeichenabstand sind überall gleich berechnet. Die Schriftbreiten der variablen Archivo und
  die Kontur der Bandnummer werden gleich dargestellt.
- **Bild:** Aufbau, Schrift, Kassette, Linien und Farben stimmen überein; die Bildähnlichkeit (SSIM) liegt je
  Ansicht zwischen 0,71 und 0,96. Die niedrigen Werte kommen von wenigen Pixeln Versatz, nicht von anderem Aussehen.

Gefundene Abweichungen, alle in der gemeinsamen Oberfläche behebbar:

| Abweichung | Wirkung | Abhilfe |
|---|---|---|
| WebKit rundet Zeilenhöhen auf ganze Pixel (z. B. 48 statt 48,6) | Inhalte sitzen je Zeile bis 0,8 px höher; auf einer langen Seite summiert sich das (60 px nach 3.800 px) | Zeilenhöhen in `base.css` so wählen, dass ganze Pixel entstehen |
| Silbentrennung trennt an anderen Stellen („KON-TEXT“ nur in WebKit) | einzelne Überschriften umbrechen anders | automatische Trennung für Überschriften abschalten oder Trennstellen vorgeben |
| Datumsformat: „So. 13.12.2026“ (WebKit) gegen „So., 13.12.2026“ (Chromium) | sichtbar in Übersicht und Folgen | Datum in `format.js` selbst zusammensetzen statt `Intl` das Trennzeichen zu überlassen |
| Zeilenumbruch an der Kante („… solltest –“) | ein Gedankenstrich rutscht in die nächste Zeile | folgt aus den Punkten oben; nach deren Behebung erneut prüfen |
| `legend` der Feldgruppen ist in WebKit zeilenbreit, in Chromium so breit wie der Text | nicht sichtbar, solange die Legende keinen Hintergrund hat | Breite festlegen |
| Tabelle der Aussprache-Liste verteilt Spaltenbreiten anders (bis 60 px) | Spalten leicht versetzt | feste Spaltenbreiten |
| Rollbalken | WebKit zeigt den schmalen System-Rollbalken | hinnehmen oder im CSS vereinheitlichen |

**Einschätzung:** Das Abbruchkriterium aus Schritt 0 greift nicht. Die Oberfläche sieht auf dem Mac wie entworfen
aus; die Abweichungen sind klein und lassen sich in der gemeinsamen Oberfläche beheben, sodass beide Systeme
gleich aussehen. „Pixelgleich“ zu Windows wird es schon wegen der unterschiedlichen Schriftglättung der Systeme
nicht. Der Abgleich mit Bildern aus der WPF-App steht aus.

### 12.3 Befunde, die den Plan ändern oder ergänzen

1. **Loopback genau binden.** Kestrels `ListenLocalhost` lauscht auch auf `::1`. Der Server muss ausdrücklich an
   `127.0.0.1` binden (im Vorversuch korrigiert und nachgemessen). Gehört in die Tests von Schritt 4.
2. **Beenden über Signal.** Der Dienst-Host fängt `SIGTERM` ab und stoppt nur sich selbst; die Fensterschleife läuft
   weiter, der Prozess bleibt stehen. In Schritt 5 muss das Stoppen des Hosts die App beenden (und umgekehrt).
   Betrifft Abmelden, Herunterfahren und den Update-Ablauf.
3. **Schlüsselbund-Werte nur in ASCII ablegen.** `security find-generic-password -w` gibt Werte mit Umlauten als
   Hex-Kette zurück. Das JSON mit den Schlüsseln wird deshalb Base64-kodiert abgelegt (Schritt 6).
4. **Bündel vor dem Paketieren selbst signieren.** `vpk pack` ohne Identität signiert nur die Startdatei ad hoc; das
   Bündel als Ganzes besteht `codesign --verify` nicht. Schritt 7 übergibt `vpk` deshalb ein fertig ad hoc
   signiertes Bündel, wie in 7.2 vorgesehen.
5. **Nachholtermin beim ersten Start.** Mit eingeschaltetem Hauptschalter startet der Zeitplan sofort einen
   Nachhol-Lauf. Beim Entwickeln auf dem Mac deshalb mit eigenem Datenordner und ausgeschaltetem Hauptschalter
   arbeiten.
6. **Claude-Prüfung schlug fehl.** `claude` wurde gefunden (`/opt/homebrew/bin/claude`), die Probeanfrage endete
   aber nach 0,2 Sekunden mit Fehler. Ursache ungeklärt; möglich ist, dass es am Start aus einer laufenden
   Claude-Sitzung lag. In Schritt 1 als Erstes auf dem Mac nachstellen.
7. **Bridge ohne Eingriff in die Oberfläche möglich.** Im Vorversuch stellte ein kleines vorgeschaltetes Skript der
   Seite `window.chrome.webview` bereit; `bridge.js` blieb unverändert. Schritt 3 kann den zweiten Transport
   trotzdem sauber in `bridge.js` einbauen, muss es aber nicht als Erstes tun.
8. **Audio-Adresse.** Wie in 4.4 geplant, genügt es, die Medienadresse in `episode-format.js` und in `MediaUrl` auf
   die eigene Herkunft umzustellen; `player.js` und die CSP blieben unverändert.
9. **Test unter Windows (14.12.2026).** Zwei Fehler in der Avalonia-Hülle, beide behoben: (a) die Oberfläche bekam
   keine Antworten, weil `bridge.js` wegen `window.chrome.webview` den WPF-Transport wählte, der Host aber über
   `window.__mitschnittReceive` antwortet (siehe 4.3); (b) Debug-Build und eigener Datenordner schrieben den
   Run-Eintrag „Mitschnitt“ der echten Installation um und löschten den alten Eintrag „NewsPlug“. Unter Windows
   pflegt die Hülle den Autostart jetzt wie auf dem Mac nur in der echten Installation
   (`DesktopServices.ManagesLoginItem`, sonst `NoLoginItem`). (c) Die Hülle legte `%AppData%\Mitschnitt` an, bevor
   sie `%AppData%\NewsPlug` übernehmen wollte; `AdoptLegacy` fand dann ein Ziel vor und übernahm nichts, die Folgen
   blieben unsichtbar. Jetzt übernimmt `AppPaths.Prepare` erst und legt dann an, wie die WPF-App. Eine Kopie der
   echten Daten (eine Folge, Datenbank vom 11.12.2026) öffnete die Hülle vollständig, Audio inklusive.
- **JavaScript-Dialoge (14.12.2026):** `Avalonia.Controls.WebView` setzt auf dem Mac nur einen `WKNavigationDelegate`,
  keinen `WKUIDelegate`. `window.confirm()` liefert dort sofort `false`, ohne etwas zu zeigen, `alert()` und
  `prompt()` ebenso. Löschen und Sperren von Quellen (und alle anderen Rückfragen) fielen deshalb stumm aus. Die
  Oberfläche fragt jetzt über ihren eigenen Dialog (`confirmDialog` in `js/dialog.js`) und benutzt keine
  JavaScript-Dialoge mehr.

### 12.4 Noch offen

- Alles unter Windows: Vergleichsbilder aus der WPF-App, Ordnerzuordnung über das WebView2-Handle, Datenordner des
  WebView, Toast mit Klick-Ziel, Tray-Symbol.
- Von Hand auf dem Mac: Kopieren und Einfügen in Eingabefeldern, Fokus nach dem Zeigen, Aussehen des Symbols in der
  Menüleiste, Ordnerdialog, die Bewegungen (Kassette ins Deck) im Vergleich zum Original.
- Update einer aus dem Netz geladenen, unsignierten App (Quarantäne).
- Ursache der gescheiterten Claude-Prüfung.
