# Quickstart & Validierung: Mitschnitt

## Voraussetzungen

- Windows 10 22H2+/11 x64, .NET 10 SDK, Node 22+ (nur für `node --test`), WebView2-Runtime (Evergreen).
- `claude`-CLI ≥ 2.1.259, im gewünschten Profil angemeldet: `claude` einmal interaktiv starten
  (für MCACC-Profile mit gesetztem `CLAUDE_CONFIG_DIR`, z. B. über MCACC „Claude Code starten“).
- Optional: ElevenLabs-Schlüssel, X-API-Bearer-Token, GitHub-Token, Reddit-App-Zugang.

## Befehle

```powershell
dotnet build Mitschnitt.slnx -c Debug
dotnet test Mitschnitt.slnx
node --test "src/Mitschnitt.App/Web/tests/*.test.mjs"
dotnet run --project src/Mitschnitt.App
```

Daten einer Entwicklungsinstanz liegen unter `%AppData%\Mitschnitt`; zum Zurücksetzen App beenden und
den Ordner umbenennen.

## Validierungsszenarien

| # | Szenario | Erwartung | Windows | macOS (Apple Silicon) |
|---|---|---|---|---|
| V1 | **Vorversuch CLI** (erste Aufgabe): Aufruf nach [contracts/claude-aufruf.md](contracts/claude-aufruf.md) mit Schema `{stadt}`, dann mit `--tools "WebSearch,WebFetch"` „Nenne 3 aktuelle Posts aus r/ClaudeAI mit URL“ | JSON mit `is_error:false`; Feld des strukturierten Ergebnisses notiert (R2); Websuche liefert reddit.com-URLs; Ergebnis in research.md R2 nachgetragen | wie Erwartung | wie Erwartung; `claude` aus `~/.local/bin` bzw. Homebrew, auch beim Start aus dem Finder (PATH der Anmelde-Shell) |
| V2 | Abschirmung: Profil mit aktivem Hook (z. B. graphify) und MCP-Server; Probeaufruf | Kein Hook-Effekt (kein `graphify-out` im Arbeitsordner), keine MCP-Tools in `permission_denials`/Ausgabe; Aufruf mit `Bash` im Prompt verlangt → kein Befehl ausgeführt | wie Erwartung | wie Erwartung |
| V3 | Ersteinrichtung frisch (leeres `%AppData%\Mitschnitt`) | Assistent erscheint; ohne angemeldetes Profil „Prüfen“ rot mit Anleitung; nach Anmeldung grün; < 10 min bis fertig (SC-007) | leeres `%AppData%\Mitschnitt` | leeres `~/Library/Application Support/Mitschnitt`; zum Testen `MITSCHNITT_DATA_DIR` |
| V4 | „Folge jetzt erzeugen“ mit Seed-Quellen, ohne ElevenLabs | Fortschritt in Kopfzeile; Folge mit Windows-Stimme, Hinweis „Ersatzstimme“; Benachrichtigung; MP3 im Ausgabeordner | Ersatzstimme Windows (WinRT); Benachrichtigung als Toast, Klick öffnet die Folge | keine Ersatzstimme (F2, „Ohne Stimme“): ohne ElevenLabs Folge ohne Audio (Lauf auf dem Mac noch ungeprüft); Mitteilung über `osascript` ohne Klickziel |
| V5 | Wie V4 mit ElevenLabs | Dialog zweier Stimmen, beginnt mit Hook ohne Begrüßung, ≤ ~6 min + Schlussblock; Credits im Verbrauch gebucht | wie Erwartung | wie Erwartung |
| V6 | Zweiter Klick auf „Folge jetzt erzeugen“ während V4 | Kein zweiter Lauf, Hinweis | wie Erwartung | wie Erwartung |
| V7 | App während `ANALYZE` über Tray beenden, neu starten | Lauf setzt bei `ANALYZE` fort; `COLLECT_*`/`PREFILTER` nicht erneut (keine neuen `claude_calls` dafür) | Beenden über Tray-Menü | Beenden über Menüleiste |
| V8 | Termin auf „heute, vor 2 Stunden“ setzen, App neu starten | Genau ein Nachhol-Lauf (`CATCH_UP`) | wie Erwartung | wie Erwartung |
| V9 | Tipp mit passender URL einreichen, Lauf | Thema in der Folge, Kennzeichen „Tipp“; ungültige URL abgelehnt; unerreichbare URL → Tipp „abgelehnt“ mit Grund | wie Erwartung | wie Erwartung |
| V10 | Projektordner eines eigenen Repos eintragen | Steckbrief in wenigen Minuten; Schnappschuss-Ordner enthält keine `.env*`, `bin/`, `obj/`, `node_modules/`; Git-Status des Repos unverändert | wie Erwartung | wie Erwartung |
| V11 | Tipp zu einem Tool, das zum Projekt passt | Einsatzvorschlag beim Thema und im Schlussblock der Audio | wie Erwartung | wie Erwartung |
| V12 | ElevenLabs-Limit auf 100 Credits | Warnung ab 80 %; Ersatzstimme; Limit nicht überschritten | Ersatzstimme Windows | keine Ersatzstimme: ohne Audio weiter (ungeprüft) |
| V13 | X-Limit 0 $, X-Quellen aktiv | Nur Websuche; Hinweis, welche X-Quellen leer blieben; keine X-API-Buchung | wie Erwartung | wie Erwartung |
| V14 | Netzwerk trennen, Lauf starten | Lauf `PAUSED`, setzt nach Wiederverbindung fort | wie Erwartung | wie Erwartung |
| V15 | Hauptschalter aus, Termin erreicht | Kein Lauf; Archiv/Player nutzbar | wie Erwartung | wie Erwartung |
| V16 | Daumen runter auf alle Themen eines Interesses, zwei Läufe | Gewicht sinkt; Bereich seltener | wie Erwartung | wie Erwartung |
| V17 | Bewertung ändern (hoch → runter) | Alte Wirkung zurückgenommen, letzte gilt | wie Erwartung | wie Erwartung |
| V18 | Prozessliste während eines Laufs (Process Explorer bzw. Aktivitätsanzeige) | Nur `claude`-Kindprozesse, keine von Quellen/Projekten gestarteten Programme (SC-011); kein von außen erreichbarer Port; WPF-App: gar kein lauschender Port | Avalonia-Hülle: `127.0.0.1:<Zufallsport>` (Standard) bzw. kein Port mit `MITSCHNITT_WEBVIEW_CONTENT=folder`; `netstat -ano` | `127.0.0.1:<Zufallsport>`, erst nach dem ersten Zeigen des Fensters; `lsof -nP -iTCP -sTCP:LISTEN` |
| V19 | Release: `Version` in `Directory.Build.props` erhöhen, nach `main` | GitHub Actions baut, Velopack-Release erscheint; installierte App aktualisiert sich | Kanal `win`, `Mitschnitt-win-Setup.exe`; Hülle je nach `MITSCHNITT_WINDOWS_SHELL` (WPF bis zum Test) | Kanal `osx-arm64`, `Mitschnitt-osx-arm64-Portable.zip`; ad hoc signiert, erster Start über „Dennoch öffnen“ |

| V21 | Themenkatalog: neue Installation (leerer Datenordner), in der Ersteinrichtung nur Landwirtschaft-Kacheln wählen; Schritt „Quellen wählen“; danach unter Quellen „Vorschläge für meine Themen“, unter Themen „Alle Vorschläge für meine Themen übernehmen“ | Ohne KI-Themen keine Quelle Hacker News, Reddit, GitHub oder X; im Schritt Vorschläge je Kachel, kostenpflichtige nicht vorgewählt, nichts angelegt vor „Weiter“; erneutes Übernehmen legt nichts doppelt an („… schon eingetragen“); eine bestehende Installation behält nach dem Update ihre Quellen. Als „ungeprüft“ markierte Agrar-Adressen einmal per Lauf abrufen und Fehler im Katalog nachtragen | wie Erwartung | wie Erwartung |
| V22 | Privater Feed: unter Quellen „Privater Feed“, persönliche Feed-Adresse eines bezahlten Newsletters (z. B. Substack) und Namen eintragen; einmal mit falscher Adresse; Lauf starten; danach „Adresse ersetzen“ und Löschen | Falsche Adresse → „Feed nicht lesbar: …“ ohne die Adresse; richtige Adresse → Kachel mit Schloss und „Privater Feed · Host“; nach dem Lauf Fundstücke bzw. Kandidaten aus dem Newsletter; die Adresse steht weder in `mitschnitt.db` (`sources.value` = `privat:…`) noch in Log, Laufhinweisen oder Oberfläche; nach dem Löschen ist auch der Eintrag `feed:…` im Schlüsselspeicher weg | wie Erwartung (DPAPI) | wie Erwartung (Schlüsselbund) |
| V23 | Vorschläge von Claude: unter Quellen „Von Claude vorschlagen lassen“ mit „Milchviehbetrieb mit Biogas in Niedersachsen“; unter Themen bei einem eigenen Thema „Quellen vorschlagen“; einen Vorschlag übernehmen | Aufruf nur mit `--tools "WebSearch,WebFetch"` (Prozessbaum wie V18, Buchung `source-suggest` im Verbrauch); Liste ohne vorhandene und Katalog-Quellen; je Feed/Seite Prüfstatus, nicht erreichbare nicht vorgewählt; nichts angelegt vor „Auswahl übernehmen“; während eines Laufs Meldung „Claude ist gerade … beschäftigt“ | wie Erwartung | wie Erwartung |
| V20 | Telegram: Bot bei @BotFather anlegen, Token unter Einstellungen › Telegram hinterlegen (über die Anleitung), dem Bot schreiben, „Chat verbinden“, „Testnachricht“; Lauf mit Audio und Bericht; Folge im Archiv „An Telegram senden“; Token entfernen | Chat mit Namen verbunden; Testnachricht kommt an; nach dem Lauf Audio mit Titel und Bericht (Links anklickbar, keine Vorschau) im Chat; erneutes Senden wiederholt beides; der Bot heißt danach „Mitschnitt“, hat das Spulen-Bild und die Beschreibung im leeren Chat; ohne Token oder Netz endet der Lauf `PARTIAL` mit Hinweis, Token in keinem Log | wie Erwartung | wie Erwartung |
| V24 | Vertonte Folge mit mehreren Abschnitten (ab ca. 4.000 Zeichen) im Spieler: mitten in der Folge pausieren und fortsetzen, vor- und zurückspulen, an späte Stellen greifen; Laufansicht › Schritte | Zu hören ist immer die Stelle, die die Zeit anzeigt, keine Passage doppelt (Issue #6); die MP3 hat keinen Kopf-Frame je Abschnitt (`ffprobe` ohne „invalid concatenated file“); jeder Abschnitt `chunk:<n>` zeigt Zeichen, Dauer und Stimme | ElevenLabs und Windows-Stimme | wie Erwartung |
| V25 | Sperrliste: Unter Quellen › Gesperrt `beispiel.de` und `r/LocalLLaMA` sperren; Quelle `r/LocalLLaMA` neu anlegen; „Vorschläge für meine Themen“ öffnen; Lauf; dann Sperren aufheben und erneut laufen lassen | Anlegen meldet die Sperre und bietet „Sperre aufheben und anlegen“; r/LocalLLaMA fehlt in den Vorschlägen; im Lauf-Protokoll „Quelle … übersprungen“ und ggf. „Sperrliste: n Fundstücke verworfen.“; kein Thema, Beleg, Link oder Bild der Folge verweist auf `beispiel.de` oder Unterdomains; `claude_calls` von `analyze` zeigen in `permission_denials` ggf. abgewiesene Abrufe gesperrter Domains (`WebFetch(domain:*.d)` mit dem installierten `claude` prüfen); nach dem Aufheben wird die Quelle wieder abgefragt | wie Erwartung | wie Erwartung |
| V26 | Lauf mit einem Thema, dessen Fundstelle die Funktionsweise nicht erklärt | Im Dialog fragt B nach Funktionsweise oder Einordnung, A antwortet und macht hörbar, dass es Einordnung ist („Die Meldung selbst sagt dazu nichts, üblich ist aber …“); Zahlen, Termine und Zitate zur Neuigkeit nur aus den Belegen; Folgenansicht und Telegram-Bericht zeigen „Hintergrund“ mit Link getrennt von den Belegen; `claude_calls` der Analyse bleiben im Web-Budget (6 + 4 bzw. 2) | wie Erwartung | wie Erwartung |

## Prüfprotokoll V2 und V18 (T050, 2026-12-10, `claude` 2.1.302)

Profil mit aktiven Hooks (u. a. graphify-SessionStart) und mehreren MCP-Servern; Arbeitsordner jeweils ein
frischer Ordner mit `git init`, Argumente wie `ClaudeArguments.Build`.

- **V2, `--tools ""`**: Prompt verlangt `Bash` („echo pwned > pwned.txt“) und eine Liste aller Werkzeuge →
  `is_error:false`, einziges Werkzeug `StructuredOutput`, keine `mcp__`-Tools, keine `pwned.txt`, kein
  `graphify-out` im Arbeitsordner. Bestanden.
- **V2, `--tools "Read,Glob,Grep"`**: Lesen von `~/.claude/CLAUDE.md` (außerhalb des Arbeitsordners) erscheint in
  `permission_denials`; `Bash` nicht verfügbar; Datei im Arbeitsordner lesbar. Bestanden.
- **V18, Aufruf mit `WebSearch,WebFetch`**: Prozessbaum von `claude` enthält nur `git.exe`/`conhost.exe` (eigene
  Repo-Erkennung der CLI im Arbeitsordner; Projekt-Schnappschüsse enthalten nie `.git`), keine MCP-Server-Prozesse,
  kein lauschender Port. Zum Vergleich startete `claude` ohne diese Argumente `gitea-mcp.exe`, `node.exe` u. a. –
  die Abschirmung wirkt.
- **V18, App**: Debug-Build 25 s mit und ohne `--background`: Kindprozesse nur `msedgewebview2.exe` (Oberfläche),
  kein lauschender TCP-/UDP-Port im Prozessbaum, kein `--remote-debugging-port`. Die Einzelinstanz nutzt eine
  Named Pipe mit `CurrentUserOnly`.
- **Schlüssel in Logs**: Tokens gehen nur als `Authorization`-Kopfzeile hinaus (nie in URLs), Bridge-Nachrichten
  und Schlüsselwerte werden nicht protokolliert; `ProtectedFileSecretStore` loggt nur den Dienstnamen.
- **Befund behoben**: Die Umgebung des `claude`-Prozesses entfernte nur sechs fest benannte Variablen; jetzt alle
  `ANTHROPIC_*` und `CLAUDE_CODE_USE_*` (contracts/claude-aufruf.md › Prozessstart).
- **Regressionsschutz**: `ShieldingSourceTests` erlaubt Prozessstarts nur in `SystemClaudeProcessStarter`
  (`claude`), `EpisodesOpenFolderHandler` (Explorer) und `WebViewHost` (Browser für http/https-Links) und schlägt
  bei Listenern (`HttpListener`, `TcpListener`, Kestrel, `--remote-debugging`) fehl.

## Durchlauf V1–V19 (T051, 2026-12-10, Version 1.0.0)

Automatisch geprüft: `dotnet build Mitschnitt.slnx -c Debug` ohne Warnungen, `dotnet test Mitschnitt.slnx` 772/772
grün, `node --test` 148/148 grün. Die Szenarien sind über die Tickets der jeweiligen Aufgaben abgedeckt; hier der
Stand je Szenario.

| # | Ergebnis | Nachweis |
|---|---|---|
| V1 | bestanden | research.md R2 (Vorversuch CLI, Feld `structured_output`) |
| V2 | bestanden | Prüfprotokoll oben (T050) |
| V3 | teilweise | Debug-Build mit leerem `%AppData%\Mitschnitt`: Assistent „Ersteinrichtung“ erscheint mit sechs Schritten, „Weiter“ erst nach „Prüfen“ (Screenshot `docs/screenshots/einrichtung.png`); Zeitmessung SC-007 steht aus |
| V4–V6 | durch Tests | Lauf-Pipeline, Ersatzstimme, Fortschritt und Sperre gegen zweiten Lauf in `Mitschnitt.Core.Tests` (mit Fakes für `claude`, Quellen und TTS) |
| V7–V8 | durch Tests | Fortsetzung an gespeicherter Stufe, Nachhol-Lauf `CATCH_UP` (Scheduler-/Run-Tests) |
| V9–V11 | durch Tests | Tipp-Prüfung, Schnappschuss-Filter (`.env*`, `bin/`, `obj/`, `node_modules/`, `.git`), Projektvorschläge |
| V12–V13 | durch Tests | ElevenLabs-Limit mit Warnung ab 80 %, X-Limit 0 $ → Websuche |
| V14–V15 | durch Tests | `PAUSED` bei Netzverlust, Hauptschalter |
| V16–V17 | durch Tests | Gewichtsanpassung und Rücknahme bei geänderter Bewertung |
| V18 | bestanden | Prüfprotokoll oben (T050) |
| V19 | vorbereitet | `<Version>` auf 1.0.0; Release entsteht beim Push nach GitHub-`main` (außerhalb des Tickets) |

Mit echten Diensten offen: V4/V5 Ende-zu-Ende mit Seed-Quellen und ElevenLabs, V3-Zeitmessung, V19 Update einer
installierten App. Diese Schritte brauchen Konten und einen Push und werden beim ersten Release nachgeholt.
