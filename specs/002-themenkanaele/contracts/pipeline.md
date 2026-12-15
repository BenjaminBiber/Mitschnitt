# Vertrag: Schritte je Laufart

Ergänzt [001/contracts/pipeline-schritte.md](../../001-desktop-app/contracts/pipeline-schritte.md).

| Schritt | Podcast | Überblick | Änderung |
|---|---|---|---|
| PRECHECK | ja | ja | Überblick: ohne Probeaufruf an Claude; ohne aktiven Kanal endet er `NOTHING` |
| COLLECT_DIRECT | ja | ja | nur Quellen, die einem aktiven Kanal dienen |
| COLLECT_WEB | ja | nein | dazu je aktivem Kanal mit Suchauftrag ein Aufruf, `item_key=channel:<id>` |
| COLLECT_X_API | ja | nein | nur Quellen, die einem aktiven Kanal dienen |
| MERGE | ja | ja | Überblick: Tipps bleiben liegen |
| PREFILTER | ja | ja | Einordnung je Kanal; `item_key=plan` hält die Pakete fest, dann `batch:<n>` |
| SELECT … FINALIZE | ja | nein | Auswahl in Blöcken (research.md › K15) |

**MERGE** `{"candidates":[…],"tips":n,"blocked":n,"carried":n}`: berührte Kandidaten, frische noch nicht eingeordnete und
(nur Podcast) frische eingeordnete früherer Läufe, die noch in keiner Folge waren.

**PREFILTER** `{"scored":n,"rejected":n,"waiting":n}`: `waiting` sind die über der Tagesobergrenze. Ohne Pakete kein Aufruf.

**SELECT** `{episodeId, kind, chars, topics[], briefs[], missing[]}`.

**ANALYZE**, **SUGGEST**: nur `depth = DEEP`. Wird eine vertiefte Meldung verworfen, bleiben die Kurzmeldungen. Erst ohne
jedes Thema ist Flaute.

Enden Überblicks-Läufe: `SUCCEEDED`, `PARTIAL` (Hinweise, auch Abo-Limit), `NOTHING` (kein Kanal aktiv), `FAILED`, `BLOCKED`.
Nie `PAUSED`.
