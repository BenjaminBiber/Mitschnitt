# Contract: Pipeline-Schritte

Ausgeführt von `RunOrchestrator`; jeder Schritt ist ein `IRunStep` mit Checkpoint in `run_steps`
([data-model.md](../data-model.md)). Ein Schritt mit `DONE`/`SKIPPED` wird bei Fortsetzung nicht neu
ausgeführt; Teilmengen werden je `item_key` gespeichert. Modelle = Voreinstellung aus `settings.models`.

Es gibt zwei Laufarten, `PODCAST` und `OVERVIEW`. Welche Schritte ein Überblicks-Lauf ausführt und wie er endet, steht in
[002/contracts/pipeline.md](../../002-themenkanaele/contracts/pipeline.md); die Tabelle hier beschreibt den Podcast-Lauf.

| # | Schritt | Modell / Tools | Eingabe | Ausgabe / Wirkung | Fehlerverhalten |
|---|---|---|---|---|---|
| 0 | `PRECHECK` | haiku / – | Einstellungen | Claude-Vorprüfung ([claude-aufruf.md](claude-aufruf.md)), Netz erreichbar, Onboarding fertig, Hauptschalter an | Onboarding nicht fertig, Hauptschalter aus oder Claude fehlt/nicht angemeldet → Lauf `BLOCKED` (Ursache mit Anleitung in `runs.notes`); Abo-Limit → `PAUSED`; kein Netz → `PAUSED` (Wiederholung alle 10 min, nach 3 h wie verpasst) |
| 1 | `COLLECT_DIRECT` | – | aktive, nicht gesperrte Quellen, die einem aktiven Themenkanal dienen: HN, GitHub, YouTube, Feed, Page-Watch, Reddit-API (gesperrte → Hinweis „Quelle … übersprungen“, spec.md › FR-059) | `findings` (je Quelle `item_key=source:<id>`, Ergebnis `{found}`), Cursor | Quelle fehlgeschlagen → Hinweis, `sources.last_error`, weiter |
| 2 | `COLLECT_WEB` | sonnet / Web | je nicht gesperrter Reddit- (ohne API-Zugang) und X-Quelle ein Aufruf (`item_key=source:<id>`), dazu je aktivem Kanal mit Suchauftrag einer (`item_key=channel:<id>`, Prompt `channel-search`); Fenster `collect_since`; gesperrte Domains als Abrufverbot | `findings` mit `fetch_path=WEB_SEARCH`; nur passende Hosts und Daten im Fenster | Aufruf fehlgeschlagen → Quelle gilt als leer (Reddit: Hinweis); Abo-Limit → `PAUSED`; nicht angemeldet → `BLOCKED` |
| 3 | `COLLECT_X_API` | – | nicht gesperrte X-Quellen ohne Treffer aus 2 (`item_key=source:<id>`) | `findings` mit `fetch_path=X_API`; Buchung im `usage_ledger` | Limit/402 → übersprungen mit Hinweis; ohne X-API-Zugang `SKIPPED`, fehlgeschlagene Websuche → Hinweis |
| 4 | `MERGE` | – | neue `findings` seit `collect_since`, offene Tipps (als Fundstück `fetch_path=TIP`, `external_id=tip:<id>`), Sperrliste | `candidates` über `TopicKey`; Updates mit `updateOf`; gesperrte Fundstücke bleiben unzugeordnet (Hinweis „Sperrliste: n Fundstücke verworfen.“), Tipps mit gesperrter Adresse → `REJECTED` mit Grund, Kandidaten nur mit gesperrten Fundstücken fallen aus der Liste; nicht gewählte `SCORED`-Kandidaten früherer Läufe mit einem Fundstück im Aktualitätsfenster (Erscheinungsdatum, sonst erste Sichtung) gehen ohne neue Bewertung mit; Ergebnis `{candidates[], tips, blocked, carried}` | keine aktive, nicht gesperrte Quelle hat geliefert und kein Tipp offen → `FAILED` |
| 5 | `PREFILTER` | haiku / – | noch nicht eingeordnete Kandidaten aus `MERGE` in Paketen à 60 (`item_key=plan` hält die Pakete fest, dann `batch:<n>`, ohne gesperrte Fundstellen), die für sie erlaubten Themenkanäle mit Blickwinkel und Stichworten (Gewicht/abgewählt), letzte 30 Bewertungen, behandelte Themen 60 Tage | je Kanal `channel_items` (`score`, `interest_ids`), `kind`, `sentence`, `duplicateOfId`, `updateOfCoveredId`; Status `SCORED`/`REJECTED` (Tipps nie) | Paket 2× wiederholen, dann Paket ohne Score (`SCORED` mit 0) und Hinweis; Dublette (`duplicateOfId`) → `REJECTED` |
| 6 | `SELECT` | – | `SCORED`-Kandidaten aus `MERGE`, Zeichenbudget (`CharacterBudget`, eigener Checkpoint `item_key=budget`) | Folge anlegen (`FULL`/`SHORT`/`NOTHING`) mit Themenbeiträgen, in Blöcken je Kanal mit vertieften Meldungen und Kurzmeldungen, alle `SELECTED` (002 › K15); Ergebnis `{episodeId, kind, chars, topics[], briefs[], missing[]}`; besteht die Folge des Laufs schon, wird sie wiederverwendet | – |
| 7 | `ANALYZE` | sonnet / Web | je vertieftem Thema der Folge aus `SELECT` mit dem Profil seines Kanals: nicht gesperrte Fundstellen + Text (`item_key=topic:<Kandidaten-ID>`), Sperrliste (`{{blocked}}`, Abrufverbote), max. 6 Web-Aufrufe für die Originalquellen plus 4 (Hauptthema) bzw. 2 für den Hintergrund, 3 parallel | Themenbeitrag mit `summary`, `facts[{text,sourceUrl}]`, `background[{question,answer,sourceUrl}]` (≤ 4, nur mit http/https-Beleg, nicht in `source_urls`), `openQuestions`, `links`, `source_urls`, `imageUrl` (sonst `PreviewImageResolver`); Belege, Hintergrund, Links, Bild und `source_urls` gesperrter Quellen werden aussortiert (Hinweis je Thema); Ergebnis `{analyzed, dropped}` | `usable:false`, keine belegte Aussage (http/https-URL), alle Belege gesperrt oder Aufruf fehlgeschlagen → Thema `DROPPED`, Themenbeitrag entfernt, Hinweis; Tipp → `REJECTED` mit Grund; bleibt kein Thema → `Nothing`; Abo-Limit → `PAUSED`, nicht angemeldet → `BLOCKED` |
| 8 | `SUGGEST` | sonnet / – | analysierte vertiefte Themen + Steckbriefe (`READY`, eingeschaltete Projekte) in einem Aufruf (`item_key=episode`) | je Thema `{fits, projectId, area, idea, benefit}`; nur `fits:true` mit bekanntem Projekt und vollständigen Angaben wird `suggestion` `{projectId, projectName, area, idea, benefit}`, sonst null; Ergebnis `{topics, suggestions}` | ohne Steckbriefe oder Themen `SKIPPED`; Aufruf fehlgeschlagen → Folge ohne Vorschläge, Hinweis; Abo-Limit → `PAUSED`, nicht angemeldet → `BLOCKED` |
| 9 | `SCRIPT` | opus / – | Blöcke je Kanal mit vertieften Themen und Kurzmeldungen, Vorschläge, Zeichenlimit, Sprechweise | `title`, `hook`, `dialogue[]`, `closing[]?`; Nachbearbeitung: Begrüßung entfernen, Regiehinweise begrenzen, wiederholte Beiträge ab 40 Zeichen entfernen (auch `closing`, das den Dialog wiederholt; Zahl als `repeats` in der Ausgabe), an Sprecherwechseln kürzen (Schlussblock zählt zum Zeichenlimit), `closing` nur bei Vorschlägen; `dialogue` endet immer mit B „Die Links findest du in der App.“, der Schlussblock folgt danach | Überlänge/falscher Anfang → 1 Korrekturaufruf; Schemafehler 2× |
| 10 | `SPEECH` | – | Skript, `PronunciationLexicon`, Budget | Stimme einmal je Lauf (`item_key=voice`), Audio je Abschnitt (`item_key=chunk:<n>`, ab 1; Schlussblock mit Stimme A; Ausgabe `{file, voice, credits, hash, chars, seconds}`, wiederverwendet nur bei passender Prüfsumme `hash` über Stimme, Stimmen-IDs, Sprechweise und Text nach Aussprache-Liste, sonst neu vertont mit Hinweis), verkettete MP3 ohne die Kopf-Frames der Abschnitte (Ausgabe `{voice, file, seconds, chunks, parts:[{chars, seconds}]}`) `media/episodes/<Folge>.mp3` mit Dauer | ElevenLabs nicht eingerichtet oder Monatskontingent reicht nicht für das ganze Skript → Windows-Stimme mit Hinweis; scheitert ElevenLabs unterwegs → ganze Folge mit Windows-Stimme (`item_key=fallback`, bezahlte Abschnitte werden nicht wiederholt); keine Stimme → Folge ohne Audio, Hinweis |
| 11 | `FINALIZE` | – | Folge | Kandidaten `COVERED`, Tipps `TAKEN`, Export in Ausgabeordner (`Mitschnitt YYYY-MM-DD – <Titel>.mp3`, ID3-Titel, vorhandene Datei → Zähler `(2)`, nie überschreiben oder löschen), Telegram-Zustellung (nur eingeschaltet und mit verbundenem Chat: Audio und/oder Bericht, bei Flaute ein kurzer Hinweis), Benachrichtigung; Flaute: Folge wird `NOTHING`. Limit-Warnungen meldet `UsageLedger` beim Buchen, den Lauf-Status der Orchestrator | Telegram fehlgeschlagen → Hinweis, `PARTIAL`; Export fehlgeschlagen → `export_status=FAILED`, Hinweis, `PARTIAL` |

**Flaute**: Wählt `SELECT` kein Thema, folgen nur `FINALIZE` (Folge `NOTHING`, Benachrichtigung
„Diesmal nichts Berichtenswertes“). Alle Quellen ausgefallen und keine Tipps → Lauf `FAILED`.

**Ablauf im Orchestrator** (`Core/Pipeline`): Ein Schritt liefert `Done`, `Skipped`, `Failed` oder
`Nothing` (Flaute). `Failed` beendet den Lauf mit `FAILED`; die Ursache steht im Checkpoint und als
Hinweis in `runs.notes`. `Nothing` markiert die Schritte bis vor `FINALIZE` als `SKIPPED` (Grund
„Flaute: kein Thema gewählt“), der Lauf endet mit `NOTHING`. Ohne Hinweise endet ein Lauf mit
`SUCCEEDED`, mit Hinweisen mit `PARTIAL`. Elemente (`item_key`) mit `DONE`/`SKIPPED` werden bei
Fortsetzung nicht wiederholt, ein fehlgeschlagenes Element entscheidet der Schritt. Abo-Limit oder
kein Netz halten Lauf und laufende Checkpoints an (`PAUSED`, neuer Versuch nach 30 bzw. 10 min, ohne Netz sofort bei
Wiederverbindung, jederzeit über `run.retry`); ist
seit 3 h kein Netz, endet der Lauf mit `FAILED` und Hinweis, der Termin gilt als verpasst. Claude nicht
nutzbar → `BLOCKED`. Ein Abbruch (App-Ende) lässt den Lauf aktiv; beim nächsten Start wird er fortgesetzt.

**Steckbrief-Auftrag** (außerhalb der Läufe, `BriefRefreshHostedService`): beim Eintragen eines
Projekts, auf Wunsch und wöchentlich; `ProjectSnapshotBuilder` → Aufruf sonnet / ReadOnlyFiles im
Schnappschuss-Ordner → `{purpose, stack, structure, openIssues[≤8]}`; läuft nie parallel zu einem
Pipeline-Schritt mit Claude-Aufruf (gemeinsame Warteschlange, ein Claude-Prozess zur Zeit außer
den 3 parallelen Analysen).

## Schemas (Auszug, vollständig als Embedded Resources)

```text
prefilter.schema   { items: [{ id, kind, channels: [{ channelId, score 0..100, interestIds[] }], sentence?, duplicateOfId?, updateOfCoveredId? }] }
websearch.schema   { findings: [{ url, title, text, publishedAt?, author?, engagement? }] }   (≤ 30)
channel-search.schema { findings: [{ url, title, text, publishedAt, author? }] }   (≤ 20)
analyze.schema     { usable, summary, facts: [{ text, sourceUrl }], background: [{ question, answer, sourceUrl }] (≤4), openQuestions[], links: [{ type, url, label }] (≤4), imageUrl? }
suggest.schema     { items: [{ topicId, fits, projectId?, area?, idea?, benefit? }] }
script.schema      { title, hook, dialogue: [{ speaker: "A"|"B", text }], closing: [{ text }] }
brief.schema       { purpose, stack[], structure, openIssues[] (≤8) }
precheck.schema    { ok }
```
