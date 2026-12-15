# Contract: Bridge Host ↔ WebView

Transport (`js/bridge.js` wählt beim Start):

- **WPF-App (WebView2):** `window.chrome.webview.postMessage` (Web → Host) und `CoreWebView2.PostWebMessageAsJson`
  (Host → Web). Herkunft wird geprüft: nur `https://app.mitschnitt.invalid`.
- **Avalonia-Hülle:** `invokeCSharpAction(JSON-Text)` (Web → Host); der Host ruft
  `window.__mitschnittReceive(JSON-Text)` über `InvokeScript` auf und übergibt die Nachricht als JSON-kodiertes
  Zeichenkettenliteral, nie als zusammengesetztes Skript. Eine Nachricht bringt hier keine Herkunft mit; stattdessen
  darf der Hauptrahmen nur die Adresse des lokalen Servers laden (docs/plan-mac-windows.md › 3.3).
- **Avalonia-Hülle unter Windows** nutzt ebenfalls WebView2; `window.chrome.webview` ist also da. Gibt es
  `window.chrome.webview`, sendet `bridge.js` darüber und empfängt auf beiden Wegen (WebView2-Ereignis und
  `window.__mitschnittReceive`), sodass dieselbe Oberfläche in WPF-App und Avalonia-Hülle verbindet.

Unbekannte Nachrichten werden geloggt und ignoriert. Geheimnisse gehen nie über die Bridge.

## Format

```json
// Anfrage (Web → Host)
{ "type": "episodes.list", "id": "r-17", "payload": { "page": 1 } }
// Antwort (Host → Web)
{ "type": "episodes.list.result", "id": "r-17", "ok": true, "payload": { … } }
{ "type": "episodes.list.result", "id": "r-17", "ok": false, "error": { "code": "VALIDATION", "message": "…" } }
// Ereignis (Host → Web, ohne id)
{ "type": "run.progress", "payload": { "runId": 12, "step": "ANALYZE", "item": "3/6", "status": "RUNNING" } }
```

Fehlercodes: `VALIDATION`, `NOT_FOUND`, `CONFLICT` (z. B. Lauf aktiv), `BLOCKED` (Eintrag ist gesperrt, die Oberfläche bietet „Sperre aufheben“ an), `UNAVAILABLE`, `INTERNAL`.

## Anfragen

| Bereich | Typen |
|---|---|
| Status | `status.get` (nächster Termin, aktiver Lauf, Hauptschalter, Claude-Prüfung) |
| Lauf | `run.start` (→ `CONFLICT` wenn aktiv), `run.retry` („Lauf erneut anstoßen“: pausierter oder offener Lauf versucht es sofort am Checkpoint → `{result: "resumed"}`; ohne aktiven Lauf, z. B. nach `FAILED`/`BLOCKED`, neuer manueller Lauf → `{result: "started"}`; arbeitet ein Lauf gerade oder fehlt die Ersteinrichtung → `CONFLICT`), `runs.list`, `runs.get` (Schritte, Hinweise, Verbrauch) |
| Folgen | `episodes.list`, `episodes.get` (Themen, Skript, `audioUrl` = `https://media.mitschnitt.invalid/…` in der WPF-App, `/media/…` auf dem Ursprung des lokalen Servers in der Avalonia-Hülle), `episodes.delete`, `episodes.openFolder` |
| Bewertung | `ratings.set` `{episodeTopicId, value: UP|DOWN|null, reason?}` (`value` muss vorhanden sein, `null` nimmt die Bewertung zurück; `reason` gilt nur zu `DOWN`, höchstens 300 Zeichen, sonst `VALIDATION`; Antwort `{episodeTopicId, rating, ratingReason}`; unbekanntes Thema → `NOT_FOUND`, ungültiger Wert → `VALIDATION`). `episodes.get` liefert je Thema `rating` und `ratingReason`. |
| Tipps | `tips.list`, `tips.add` `{url, note?}` (→ `VALIDATION`), `tips.delete` (nur `OPEN`) |
| Quellen | `sources.list` (`items` nach Typ, mit `lastFetchedAt`, `lastError`, `fetchPath` = üblicher Weg `DIRECT`/`WEB_SEARCH`, `lastFetchPath` = Weg des letzten Fundstücks, `isPrivate` und `host` bei privaten Feeds, `blocked` = eine Sperre trifft die Quelle), `sources.add` `{type, value, label?, isShowcaseSource?, unblock?}` (Wert je Typ geprüft und bereinigt → `VALIDATION`, Dublette → `CONFLICT`, gesperrt → `BLOCKED`, mit `unblock: true` werden die treffenden Sperren vorher aufgehoben), `sources.update` `{id, value, label?, isShowcaseSource?, unblock?}` (Typ bleibt; neuer Wert setzt Cursor und Fehler zurück; gesperrter neuer Wert → `BLOCKED` wie bei `sources.add`), `sources.delete` `{id}`, `sources.toggle` `{id, enabled}`, `sources.suggestions` `{channelId?}` (Vorschläge aus dem Themenkatalog), `sources.addMany` `{items}` (mehrere übernehmen, ohne Dubletten und ohne Gesperrtes), `sources.addPrivateFeed` `{url, label}` (gesperrte Domain → `BLOCKED`) und `sources.replacePrivateFeed` `{id, url}` (privater Feed eines bezahlten Newsletters; die Adresse geht nur in diese Richtung), `sources.suggestWithClaude` `{topic}` oder `{interestId}` (Vorschläge von Claude, geprüft, nichts angelegt) |
| Sperrliste | `blocks.list`, `blocks.add`, `blocks.addForSource`, `blocks.remove` (spec.md › FR-059; Nutzdaten unten) |
| Themen | `interests.list` (mit den Themenkanälen), `interests.add`, `interests.update`, `interests.delete`, `interests.toggle` |
| Kanäle, Überblick | `channels.*`, `overview.*`, `sources.setChannels`, `sources.coverage`: siehe [002/contracts/bridge.md](../../002-themenkanaele/contracts/bridge.md) |
| Projekte | `projects.list`, `projects.pickFolder` (nativer Ordnerdialog), `projects.add`, `projects.remove`, `projects.refreshBrief`, `projects.saveNotes` |
| Verbrauch | `usage.month` `{month}` (Claude je Lauf/Schritt, ElevenLabs, X, Limits) |
| Einstellungen | `settings.get`, `settings.save` (Validierung wie data-model), `secrets.status`, `secrets.set` `{service, value}` (Wert geht nur in diese Richtung), `secrets.clear`, `claude.profiles` (Standard + MCACC-Profile), `claude.check`, `speech.voices`, `speech.preview` `{text}`, `pronunciations.*`, `outputFolder.pick` |
| Ersteinrichtung | `onboarding.state`, `onboarding.complete` |
| Shell | `shell.openExternal` `{url}` (nur `http(s)`), `app.version` (→ `{version, platform}`, `platform` = `windows`, `macos` oder `linux`), `update.get`, `update.check`, `update.install` (siehe Updates) |

### Nutzdaten Status, Lauf und Folgen

Zustände und Arten wie in data-model.md (`RUNNING`, `FULL`, …); Zeitpunkte als ISO-8601.

| Typ | Anfrage | Antwort |
|---|---|---|
| `status.get` | – | `{enabled, onboardingCompleted, nextRunAt?, activeRun?: {runId, status, step?, item?, stepStatus?, message?}, lastRun?: {id, status, startedAt, finishedAt?, message?, episodeId?}, latestEpisode?: Folgenkarte, usage?: {month, claudeCalls, claudeCostUsd, elevenlabsPercent?, xPercent?}, openTips}` |
| `run.start` | – | `{started: true}`; `CONFLICT`, solange ein Lauf `RUNNING`/`PAUSED` ist oder gerade startet |
| `runs.get` | `{id}` | `{id, kind, trigger, status, scheduledFor?, startedAt, finishedAt?, claudeProfile?, notes[], steps: [{step, itemKey, source?, channel?, status, error?, detail?, attempts, startedAt?, finishedAt?}] (`detail` bei `SPEECH`/`chunk:<n>`: Zeichen, Dauer, Stimme, ggf. „auffällig lang“), usage: [{step, calls, inputTokens, outputTokens, webSearches, reportedCostUsd?, durationMs}], episodeId?}` |
| `episodes.list` | – | `{items: Folgenkarte[]}`, neueste zuerst |
| `episodes.get` | `{id}` | `{episode: Folgenkarte, script: {dialogue, closing?}, topics: [{id, position, title, summary, isMain, isShowcase, isUpdate, updateOfEpisodeId?, isTip, imageUrl?, facts, background, openQuestions, links, sourceUrls, suggestion?, rating?, channelId?, channelName?, depth: DEEP\|BRIEF}], notes[], missingChannels[], exportPath?, exportStatus?}` |
| `episodes.delete` | `{id}` | `{id}`; löscht Folge und Audio im Archiv, nie die Kopie im Ausgabeordner (FR-036) |
| `episodes.openFolder` | `{id}` | `{path}`; Explorer zeigt die Kopie im Ausgabeordner, sonst die Audio im Archiv, sonst den Medienordner |

`source` nur bei `itemKey` `source:<id>` einer noch vorhandenen Quelle: `{id, type, value, label?}` wie in `sources.list`;
die Lauf-Ansicht zeigt dafür Anbieter-Zeichen und Namen statt der Kennung.

Folgenkarte: `{id, runId, kind, title, hook, createdAt, durationSeconds?, topicCount, isNothing, usesFallbackVoice, audioUrl?}`.
Fehlende oder ungültige `id` → `VALIDATION`, unbekannte → `NOT_FOUND`. `nextRunAt` ist der nächste Termin laut Zeitplan (`null` bei
abgeschaltetem Hauptschalter); `usage` = laufender Monat, Prozent bezogen auf das Limit (`null` ohne Limit).

### Nutzdaten Verbrauch

| Typ | Anfrage | Antwort |
|---|---|---|
| `usage.month` | `{month?}` (`YYYY-MM`, Ortszeit; ohne Angabe der aktuelle Monat) | `{month, currentMonth, claude: {calls, inputTokens, outputTokens, webSearches, reportedCostUsd?, durationMs, byKind: [{kind?, runs, calls, inputTokens, outputTokens, webSearches, reportedCostUsd?, durationMs}], runs: [{runId?, kind?, status?, startedAt?, calls, inputTokens, outputTokens, webSearches, reportedCostUsd?, durationMs, steps: [{step, calls, inputTokens, outputTokens, webSearches, reportedCostUsd?, durationMs}]}]}, services: [{service, unit, used, limit, percent, warnAtPercent, warningReached}]}` |

`claude.runs`: Läufe mit Aufrufen im Monat, neueste zuerst; Aufrufe ohne Lauf stehen zuletzt mit `runId` = `null`.
`steps` in Pipeline-Reihenfolge, Form wie `usage` in `runs.get`. `services`: `ELEVENLABS` (`unit` `CREDITS`) und `X_API`
(`unit` `USD`); `used` enthält offene Vormerkungen, `limit` ist der heutige Wert aus den Einstellungen, `percent` der Anteil
in Prozent (nicht begrenzt, 0 bei Limit 0). Ungültiger `month` → `VALIDATION`. `usage.warning` `{service, percent}` kommt
einmal je Monat und Dienst bei der Buchung, die die Warnschwelle erreicht (`percent` auf ganze Prozent abgerundet).

### Nutzdaten Projekte

| Typ | Anfrage | Antwort |
|---|---|---|
| `projects.list` | – | `{items: Projekt[]}` nach Name |
| `projects.pickFolder` | – | `{path}`; `path` ist `null`, wenn der Dialog abgebrochen wurde |
| `projects.add` | `{path, name?}` | `Projekt`; `VALIDATION` bei relativem oder fehlendem Ordner, `CONFLICT` wenn schon eingetragen; fordert den Steckbrief an |
| `projects.remove` | `{id}` | `{id}`; löscht Steckbrief und Notizen, Vorschläge in bestehenden Folgen bleiben |
| `projects.refreshBrief` | `{id}` | `Projekt`; fordert sofort einen neuen Steckbrief an, `UNAVAILABLE` ohne laufenden Steckbrief-Dienst |
| `projects.saveNotes` | `{id, notes}` | `Projekt`; leere Notizen werden gelöscht, höchstens 4.000 Zeichen |

Projekt: `{id, name, path, enabled, brief?: {purpose, stack, structure, openIssues[]}, notes?, briefStatus, briefUpdatedAt?}`
(`briefStatus` = `PENDING`, `READY`, `STALE`, `FAILED`).

### Nutzdaten Themen

| Typ | Anfrage | Antwort |
|---|---|---|
| `interests.list` | – | `{items: Thema[], channels: Kanal[]}`; Kanal wie in `channels.list` (002/contracts/bridge.md), darin `suggestTotal`/`suggestMissing` = Quellenvorschläge für die gewählten Themen des Kanals bzw. davon noch nicht eingetragene (wie `sources.suggestions {channelId}`); vorgegebene Kacheln zuerst, dann eigene, jeweils nach ID |
| `interests.add` | `{channelId, name, description?}` | `{item: Thema}`; das neue Thema ist ausgewählt |
| `interests.update` | `{id, name, description?, channelId?}` | `{item: Thema}`; nur eigene Themen, vorgegebene → `CONFLICT` |
| `interests.delete` | `{id}` | `{id}`; nur eigene Themen, vorgegebene → `CONFLICT` |
| `interests.toggle` | `{id, selected}` | `{item: Thema}`; gilt für Kacheln und eigene Themen |
| `sources.suggestions` | `{channelId?}` | `{items: Vorschlag[]}` aus dem Themenkatalog (research.md › R16): Einträge der gewählten Kacheln und die allgemeinen Einträge der Vorlage jedes Kanals mit mindestens einem gewählten Thema; mit `channelId` nur dieser Kanal, Kanal ohne Vorlage → `[]`. Kachel-Treffer zuerst, dann `free` vor `partial` vor `paid`. Gesperrte Quellen fehlen (`ISourceSuggestionFilter`) |
| `sources.addMany` | `{items: [{type, value, label?, isShowcaseSource?, channelIds?}]}` (höchstens 200) | `{added, skipped}`; prüft und bereinigt jeden Wert wie `sources.add` (ein ungültiger Eintrag → `VALIDATION`, dann wird nichts angelegt); schon vorhandene Quellen, gesperrte Quellen und Dubletten in der Anfrage (Typ + bereinigter Wert, ohne Groß-/Kleinschreibung) werden übersprungen. Neue Quellen sind eingeschaltet |

| `sources.addPrivateFeed` | `{url, label, channelIds?}` (Adresse höchstens 2048 Zeichen, Anzeigename Pflicht) | Quelle wie in `sources.list`, `type` `FEED`, `value` nur der Verweis `privat:<id>`, `isPrivate: true`, `host` (nur der Host der Adresse). Die App prüft http/https und ruft den Feed einmal ab (lesbares RSS/Atom, sonst `VALIDATION` „Feed nicht lesbar: …“ ohne Adresse); derselbe Feed als privater oder öffentlicher Feed → `CONFLICT`. Die Adresse liegt danach im Schlüsselspeicher unter `feed:<id>` (research.md › R17), nie in Datenbank, Antwort, Log oder Laufhinweis |
| `sources.replacePrivateFeed` | `{id, url}` | Quelle; ersetzt die Adresse eines privaten Feeds (gleiche Prüfung), Cursor und Fehler beginnen neu; kein privater Feed → `VALIDATION`, unbekannte `id` → `NOT_FOUND`. `sources.update` ändert bei privaten Feeds nur Anzeigename und Showcase, `sources.delete` entfernt auch die Adresse |

| `sources.suggestWithClaude` | `{topic}` (1–300 Zeichen), `{interestId}` oder `{channelId}` (sucht zu Name und Blickwinkel) | `{items: Vorschlag[]}` mit `probe: {ok, message}` je Eintrag; ruft Claude nur mit `WebSearch,WebFetch` (contracts/claude-aufruf.md › Quellenvorschläge), verwirft ungültige, nicht erlaubte, doppelte, schon vorhandene, im Themenkatalog stehende und gesperrte Einträge; Feeds und Seiten ruft die App einmal ab (`checked` = erreichbar), andere Arten sind nur im Format geprüft. Kann Minuten dauern (Oberfläche wartet bis 6 min). Kein Thema → `VALIDATION`, unbekanntes Thema → `NOT_FOUND`, Claude belegt → `CONFLICT`, Claude nicht nutzbar/Limit/Zeitgrenze → `UNAVAILABLE`. Übernommen wird nur über `sources.addMany` |

Vorschlag: `{type, value, label, channelIds[], tiles[], access: free|partial|paid, reason, checked, isShowcaseSource, exists, probe?}`.
`tiles` nennt die gewählten Kacheln, zu denen der Vorschlag passt (leer = allgemeine Quelle der Vorlage); `checked` false
heißt, die Adresse wurde vor der Aufnahme in den Katalog nicht abgerufen (Oberfläche: „ungeprüft“); `exists` = schon
eingetragen. Vorschläge sind Daten: angelegt wird nur, was die Oberfläche nach Bestätigung mit `sources.addMany` schickt.

Thema: `{id, channelId, name, description?, predefined, selected, weight}`. Name 1–80 Zeichen, Beschreibung höchstens 300; der
Name ist je Kanal ohne Beachtung der Groß-/Kleinschreibung eindeutig (sonst `VALIDATION`), unbekannte `id` → `NOT_FOUND`.
Das Gewicht (0,2–2,0) wird nur angezeigt. Die Mindestauswahl von 3 Themen prüft die Ersteinrichtung, nicht `interests.toggle`.

### Nutzdaten Sperrliste

| Typ | Anfrage | Antwort |
|---|---|---|
| `blocks.list` | – | `{items: Sperre[]}` nach Art und Wert |
| `blocks.add` | `{kind, value}` | `Sperre`; Wert wird normalisiert (Domain: ohne Schema, `www.`, Port, Pfad, Punycode; Konten ohne `@`/`r/`, Adressen wie `https://x.com/<h>` erlaubt). Ungültig oder unbekannte Art → `VALIDATION`, schon gesperrt → `CONFLICT` |
| `blocks.addForSource` | `{id}` | `Sperre`; sperrt Subreddit (Reddit), Konto (X-Account) oder Domain der Adresse (Feed, Seitenbeobachtung). Andere Typen → `VALIDATION`, unbekannte Quelle → `NOT_FOUND`, schon gesperrt → `CONFLICT` |
| `blocks.remove` | `{id}` | `{id}`; unbekannte Sperre → `NOT_FOUND` |

Sperre: `{id, kind, value, createdAt}`; `kind` ist `DOMAIN`, `X_ACCOUNT`, `SUBREDDIT` oder `GITHUB_OWNER`. Eine Domain
sperrt auch alle Unterdomains. Die Sperrliste gilt global; Abgleich siehe data-model.md › `source_blocks`.

### Nutzdaten Ersteinrichtung, Claude, Stimmen, Ausgabeordner

| Typ | Anfrage | Antwort |
|---|---|---|
| `onboarding.state` | – | Stand `{completed, minInterests, selectedInterests, claudeProfile, sources: [{type, total, enabled, labels[]}], projects, speechProvider, elevenLabsConfigured, outputFolder?}` |
| `onboarding.complete` | `{claudeProfile, speechProvider: elevenlabs\|windows, elevenLabsKey?, outputFolder?}` | Stand wie `onboarding.state` mit `completed: true`; weniger als 3 ausgewählte Themen, unbekanntes Konto, ElevenLabs ohne Schlüssel oder fehlender Ordner → `VALIDATION` |
| `claude.profiles` | – | `{items: [{key, label, isStandard}], selected}`; `key` ist der Wert für `settings.claude.profile` (`standard` oder MCACC-Profilname) |
| `claude.check` | `{profile?}` (ohne: Konto aus den Einstellungen) | `{ok, status, profile, version?, message, hint?, detail?}`; `status` = Klassifikation (`Ok`, `Auth`, `NotInstalled`, `UsageLimit`, `Timeout`, `SchemaError`, `Error`), `hint` = Anleitung für den Nutzer; dauert bis gut 2 min |
| `speech.voices` | – | `{windows: [{id, name, language}], elevenLabsConfigured}`; nur deutsche Windows-Stimmen, auf dem Mac immer leer |
| `speech.elevenVoices` | – | `{items: [{id, name, details, category}]}`; Stimmen aus dem ElevenLabs-Konto nach Name, kostet keine Credits; ohne Schlüssel oder bei Ablehnung `UNAVAILABLE` |
| `outputFolder.pick` | – | `{path}`; `null` bei Abbruch des Ordnerdialogs |

Der ElevenLabs-Schlüssel aus `onboarding.complete` geht nur Richtung Host in den Schlüsselspeicher, nie zurück. Solange
`onboardingCompleted` `false` ist, zeigt die Oberfläche nur den Assistenten und `run.start` antwortet mit `CONFLICT`;
ein Lauf aus Zeitplan, Tray oder `--run-now` endet in `PRECHECK` mit `BLOCKED`.

### Nutzdaten Einstellungen

| Typ | Anfrage | Antwort |
|---|---|---|
| `settings.get` | – | Objekt im Format von `settings.json` (Enums als Text, z. B. `"Tuesday"`, `"elevenlabs"`) |
| `settings.save` | vollständiges Objekt wie `settings.get`; fehlende Felder bekommen Defaults | gespeichertes Objekt; `VALIDATION` mit allen Meldungen, eine je Zeile. `onboardingCompleted` bleibt wie gespeichert (setzt nur `onboarding.complete`), ebenso `telegram.chatId` und `telegram.chatName` (setzen nur `telegram.connect` und `telegram.disconnect`) |
| `secrets.status` | – | `{items: [{service, label, hint, isSet}]}` für `elevenlabs`, `x`, `reddit-client-id`, `reddit-client-secret`, `github`, `telegram` – nie ein Wert |
| `secrets.set` | `{service, value}` | `{service, label, hint, isSet}`; unbekannter Dienst, leerer Wert oder Steuerzeichen → `VALIDATION` |
| `secrets.clear` | `{service}` | wie `secrets.set` |
| `pronunciations.list` | – | `{items: [{id, term, spoken, enabled}]}` nach Begriff |
| `pronunciations.add` | `{term, spoken, enabled?}` | Eintrag; doppelter Begriff (Groß-/Kleinschreibung beachtet) → `CONFLICT` |
| `pronunciations.update` | `{id, term, spoken, enabled?}` (ohne `enabled` bleibt der Schalter) | Eintrag; unbekannte `id` → `NOT_FOUND` |
| `pronunciations.delete` | `{id}` | `{id}` |
| `speech.preview` | `{text, speech?}`; `text` ≤ 200 Zeichen, `speech` wie `settings.speech` für ungespeicherte Stimmen | `{audioUrl, provider, credits}`; spricht den Text mit Stimme A und B samt Aussprache-Liste, MP3 unter `media/preview/` (nur die jüngste bleibt). Kein Schlüssel, Limit erreicht oder Dienst lehnt ab → `UNAVAILABLE`; zweite Probe gleichzeitig → `CONFLICT` |

### Nutzdaten Telegram

| Typ | Anfrage | Antwort |
|---|---|---|
| `telegram.status` | – | `TelegramStatus` `{tokenSet, connected, chatId?, chatName?, botName?, enabled, sendAudio, sendReport, profile?}` |
| `telegram.profile` | – | `{botName?, changed, notes}`; setzt Name, Beschreibung, Kurzbeschreibung und – solange der Bot keins hat – das Profilbild. `changed` nennt „Name“, „Beschreibung“, „Bild“; was nicht ging, steht als Satz in `notes`. Kein Token, Token abgelehnt oder Telegram nicht erreichbar → `UNAVAILABLE` |
| `telegram.connect` | – | `TelegramStatus` mit `botName` und `profile` (wie `telegram.profile`, Fehler dort nur als `notes`); liest über `getUpdates` die jüngste Nachricht aus einem privaten Chat an den Bot und speichert dessen Chat. Kein Token → `UNAVAILABLE`; noch keine Nachricht an den Bot → `NOT_FOUND`; Telegram lehnt ab oder ist nicht erreichbar → `UNAVAILABLE` |
| `telegram.disconnect` | – | `TelegramStatus`; vergisst den Chat, der Token bleibt |
| `telegram.test` | – | `TelegramStatus`; schickt eine Testnachricht. Kein Token oder kein Chat → `UNAVAILABLE` |
| `telegram.sendEpisode` | `{id}` | `{audio, report}` (je gesendet ja/nein); schickt die Folge nach den Schaltern Audio/Bericht, auch wenn die automatische Zustellung aus ist. Unbekannte Folge → `NOT_FOUND`; nicht verbunden oder Fehler beim Senden → `UNAVAILABLE` |

Der Bot-Token liegt als Dienst `telegram` im Schlüsselspeicher (`secrets.set`) und erscheint nie in einer Antwort, einer
Meldung oder im Log; Fehlermeldungen nennen nur HTTP-Status und die Beschreibung von Telegram.

## Ereignisse

`run.progress` `{runId, status, step?, item?, stepStatus?, message?}`, `run.finished` `{runId, status, episodeId?, message?}`
(`message` = Ursache bei Abbruch oder Pause), `episode.created`, `brief.updated`
`{projectId}`, `usage.warning` `{service, percent}`, `navigate` `{route}` (z. B. nach Klick auf eine
Benachrichtigung), `status.changed` `{enabled}` (Hauptschalter im Tray umgeschaltet), `player.play` `{episode: Folgenkarte}`
(Tray „Letzte Folge abspielen“; die Oberfläche öffnet die Folge unter `#/episodes/<id>` im Deck und spielt sie), `update.changed` `{UpdateState}` (Suche, Download-Fortschritt oder Ergebnis; auch vom
Tray „Nach Updates suchen“ ausgelöst).

### Updates

| Typ | Anfrage | Antwort |
|---|---|---|
| `update.get` | – | `UpdateState` |
| `update.check` | – | `UpdateState` nach der Suche in den GitHub Releases; Netzfehler stehen als `status: "Error"` im Zustand |
| `update.install` | – | lädt das gefundene Update und startet die App neu (bei Erfolg endet der Prozess ohne Antwort); ohne gefundenes Update `CONFLICT` |

`UpdateState`: `{status, currentVersion, availableVersion?, notes?, progress, error?, checkedAt?}`; `status` ist einer von
`Idle`, `NotInstalled` (läuft nicht aus dem Installer), `Checking`, `UpToDate`, `Available`, `Downloading`, `Ready`, `Error`.
