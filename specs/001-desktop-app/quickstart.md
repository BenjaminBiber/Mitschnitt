# Quickstart & Validierung: Mitschnitt

## Voraussetzungen

- Windows 10 22H2+/11 x64, .NET 10 SDK, Node 22+ (nur für `node --test`), WebView2-Runtime (Evergreen).
- `claude`-CLI ≥ 2.1, im gewünschten Profil angemeldet: `claude` einmal interaktiv starten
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

| # | Szenario | Erwartung |
|---|---|---|
| V1 | **Vorversuch CLI** (erste Aufgabe): Aufruf nach [contracts/claude-aufruf.md](contracts/claude-aufruf.md) mit Schema `{stadt}`, dann mit `--tools "WebSearch,WebFetch"` „Nenne 3 aktuelle Posts aus r/ClaudeAI mit URL“ | JSON mit `is_error:false`; Feld des strukturierten Ergebnisses notiert (R2); Websuche liefert reddit.com-URLs; Ergebnis in research.md R2 nachgetragen |
| V2 | Abschirmung: Profil mit aktivem Hook (z. B. graphify) und MCP-Server; Probeaufruf | Kein Hook-Effekt (kein `graphify-out` im Arbeitsordner), keine MCP-Tools in `permission_denials`/Ausgabe; Aufruf mit `Bash` im Prompt verlangt → kein Befehl ausgeführt |
| V3 | Ersteinrichtung frisch (leeres `%AppData%\Mitschnitt`) | Assistent erscheint; ohne angemeldetes Profil „Prüfen“ rot mit Anleitung; nach Anmeldung grün; < 10 min bis fertig (SC-007) |
| V4 | „Folge jetzt erzeugen“ mit Seed-Quellen, ohne ElevenLabs | Fortschritt in Kopfzeile; Folge mit Windows-Stimme, Hinweis „Ersatzstimme“; Benachrichtigung; MP3 im Ausgabeordner |
| V5 | Wie V4 mit ElevenLabs | Dialog zweier Stimmen, beginnt mit Hook ohne Begrüßung, ≤ ~6 min + Schlussblock; Credits im Verbrauch gebucht |
| V6 | Zweiter Klick auf „Folge jetzt erzeugen“ während V4 | Kein zweiter Lauf, Hinweis |
| V7 | App während `ANALYZE` über Tray beenden, neu starten | Lauf setzt bei `ANALYZE` fort; `COLLECT_*`/`PREFILTER` nicht erneut (keine neuen `claude_calls` dafür) |
| V8 | Termin auf „heute, vor 2 Stunden“ setzen, App neu starten | Genau ein Nachhol-Lauf (`CATCH_UP`) |
| V9 | Tipp mit passender URL einreichen, Lauf | Thema in der Folge, Kennzeichen „Tipp“; ungültige URL abgelehnt; unerreichbare URL → Tipp „abgelehnt“ mit Grund |
| V10 | Projektordner eines eigenen Repos eintragen | Steckbrief in wenigen Minuten; Schnappschuss-Ordner enthält keine `.env*`, `bin/`, `obj/`, `node_modules/`; Git-Status des Repos unverändert |
| V11 | Tipp zu einem Tool, das zum Projekt passt | Einsatzvorschlag beim Thema und im Schlussblock der Audio |
| V12 | ElevenLabs-Limit auf 100 Credits | Warnung ab 80 %; Ersatzstimme; Limit nicht überschritten |
| V13 | X-Limit 0 $, X-Quellen aktiv | Nur Websuche; Hinweis, welche X-Quellen leer blieben; keine X-API-Buchung |
| V14 | Netzwerk trennen, Lauf starten | Lauf `PAUSED`, setzt nach Wiederverbindung fort |
| V15 | Hauptschalter aus, Termin erreicht | Kein Lauf; Archiv/Player nutzbar |
| V16 | Daumen runter auf alle Themen eines Interesses, zwei Läufe | Gewicht sinkt; Bereich seltener |
| V17 | Bewertung ändern (hoch → runter) | Alte Wirkung zurückgenommen, letzte gilt |
| V18 | Prozessliste während eines Laufs (Process Explorer) | Nur `claude`-Kindprozesse, keine von Quellen/Projekten gestarteten Programme (SC-011); kein lauschender Port (`netstat -ano`); Avalonia-Hülle (macOS): nur `127.0.0.1:<Zufallsport>` und erst nach dem ersten Zeigen des Fensters (`lsof -nP -iTCP -sTCP:LISTEN`) |
| V19 | Release: `Version` in `Directory.Build.props` erhöhen, nach `main` | GitHub Actions baut, Velopack-Release erscheint; installierte App aktualisiert sich |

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
