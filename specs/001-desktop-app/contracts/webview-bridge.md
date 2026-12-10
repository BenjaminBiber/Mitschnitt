# Contract: Bridge Host ↔ WebView

Transport: `window.chrome.webview.postMessage` (Web → Host) und `CoreWebView2.PostWebMessageAsJson`
(Host → Web). Herkunft wird geprüft: nur `https://app.newsplug.invalid`. Unbekannte Nachrichten werden
geloggt und ignoriert. Geheimnisse gehen nie über die Bridge.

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

Fehlercodes: `VALIDATION`, `NOT_FOUND`, `CONFLICT` (z. B. Lauf aktiv), `UNAVAILABLE`, `INTERNAL`.

## Anfragen

| Bereich | Typen |
|---|---|
| Status | `status.get` (nächster Termin, aktiver Lauf, Hauptschalter, Claude-Prüfung) |
| Lauf | `run.start` (→ `CONFLICT` wenn aktiv), `run.retry`, `runs.list`, `runs.get` (Schritte, Hinweise, Verbrauch) |
| Folgen | `episodes.list`, `episodes.get` (Themen, Skript, `audioUrl` = `https://media.newsplug.invalid/…`), `episodes.delete`, `episodes.openFolder` |
| Bewertung | `ratings.set` `{episodeTopicId, value: UP|DOWN|null}` |
| Tipps | `tips.list`, `tips.add` `{url, note?}` (→ `VALIDATION`), `tips.delete` (nur `OPEN`) |
| Quellen | `sources.list`, `sources.add`, `sources.update`, `sources.delete`, `sources.toggle` |
| Themen | `interests.list`, `interests.add`, `interests.update`, `interests.delete`, `interests.toggle` |
| Projekte | `projects.list`, `projects.pickFolder` (nativer Ordnerdialog), `projects.add`, `projects.remove`, `projects.refreshBrief`, `projects.saveNotes` |
| Verbrauch | `usage.month` `{month}` (Claude je Lauf/Schritt, ElevenLabs, X, Limits) |
| Einstellungen | `settings.get`, `settings.save` (Validierung wie data-model), `secrets.status`, `secrets.set` `{service, value}` (Wert geht nur in diese Richtung), `secrets.clear`, `claude.profiles` (Standard + MCACC-Profile), `claude.check`, `speech.voices`, `speech.preview` `{text}`, `pronunciations.*`, `outputFolder.pick` |
| Ersteinrichtung | `onboarding.state`, `onboarding.complete` |
| Shell | `shell.openExternal` `{url}` (nur `http(s)`), `app.version`, `update.check` |

### Nutzdaten Status, Lauf und Folgen

Zustände und Arten wie in data-model.md (`RUNNING`, `FULL`, …); Zeitpunkte als ISO-8601.

| Typ | Anfrage | Antwort |
|---|---|---|
| `status.get` | – | `{enabled, onboardingCompleted, nextRunAt?, activeRun?: {runId, status, step?, item?, stepStatus?, message?}, lastRun?: {id, status, startedAt, finishedAt?, message?, episodeId?}, latestEpisode?: Folgenkarte}` |
| `run.start` | – | `{started: true}`; `CONFLICT`, solange ein Lauf `RUNNING`/`PAUSED` ist oder gerade startet |
| `runs.get` | `{id}` | `{id, trigger, status, scheduledFor?, startedAt, finishedAt?, claudeProfile?, notes[], steps: [{step, itemKey, status, error?, attempts, startedAt?, finishedAt?}], usage: [{step, calls, inputTokens, outputTokens, webSearches, reportedCostUsd?, durationMs}], episodeId?}` |
| `episodes.list` | – | `{items: Folgenkarte[]}`, neueste zuerst |
| `episodes.get` | `{id}` | `{episode: Folgenkarte, script: {dialogue, closing?}, topics: [{id, position, title, summary, isMain, isShowcase, isUpdate, updateOfEpisodeId?, isTip, imageUrl?, facts, openQuestions, links, sourceUrls, suggestion?, rating?}], notes[], exportPath?, exportStatus?}` |
| `episodes.delete` | `{id}` | `{id}`; löscht Folge und Audio im Archiv, nie die Kopie im Ausgabeordner (FR-036) |
| `episodes.openFolder` | `{id}` | `{path}`; Explorer zeigt die Kopie im Ausgabeordner, sonst die Audio im Archiv, sonst den Medienordner |

Folgenkarte: `{id, runId, kind, title, hook, createdAt, durationSeconds?, topicCount, isNothing, usesFallbackVoice, audioUrl?}`.

### Nutzdaten Einstellungen

| Typ | Anfrage | Antwort |
|---|---|---|
| `settings.get` | – | Objekt im Format von `settings.json` (Enums als Text, z. B. `"Tuesday"`, `"elevenlabs"`) |
| `settings.save` | vollständiges Objekt wie `settings.get`; fehlende Felder bekommen Defaults | gespeichertes Objekt; `VALIDATION` mit allen Meldungen, eine je Zeile. `onboardingCompleted` bleibt wie gespeichert (setzt nur `onboarding.complete`) |
| `secrets.status` | – | `{items: [{service, label, hint, isSet}]}` für `elevenlabs`, `x`, `reddit-client-id`, `reddit-client-secret`, `github` – nie ein Wert |
| `secrets.set` | `{service, value}` | `{service, label, hint, isSet}`; unbekannter Dienst, leerer Wert oder Steuerzeichen → `VALIDATION` |
| `secrets.clear` | `{service}` | wie `secrets.set` |
| `pronunciations.list` | – | `{items: [{id, term, spoken, enabled}]}` nach Begriff |
| `pronunciations.add` | `{term, spoken, enabled?}` | Eintrag; doppelter Begriff (Groß-/Kleinschreibung beachtet) → `CONFLICT` |
| `pronunciations.update` | `{id, term, spoken, enabled?}` (ohne `enabled` bleibt der Schalter) | Eintrag; unbekannte `id` → `NOT_FOUND` |
| `pronunciations.delete` | `{id}` | `{id}` |
| `speech.preview` | `{text, speech?}`; `text` ≤ 200 Zeichen, `speech` wie `settings.speech` für ungespeicherte Stimmen | `{audioUrl, provider, credits}`; spricht den Text mit Stimme A und B samt Aussprache-Liste, MP3 unter `media/preview/` (nur die jüngste bleibt). Kein Schlüssel, Limit erreicht oder Dienst lehnt ab → `UNAVAILABLE`; zweite Probe gleichzeitig → `CONFLICT` |
Fehlende oder ungültige `id` → `VALIDATION`, unbekannte → `NOT_FOUND`. `nextRunAt` bleibt `null`, bis der Zeitplan
(`ScheduleCalculator`) angebunden ist.

## Ereignisse

`run.progress` `{runId, status, step?, item?, stepStatus?, message?}`, `run.finished` `{runId, status, episodeId?, message?}`
(`message` = Ursache bei Abbruch oder Pause), `episode.created`, `brief.updated`
`{projectId}`, `usage.warning` `{service, percent}`, `navigate` `{route}` (z. B. nach Klick auf eine
Benachrichtigung).
