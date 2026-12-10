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

## Ereignisse

`run.progress`, `run.finished` `{runId, status, episodeId?}`, `episode.created`, `brief.updated`
`{projectId}`, `usage.warning` `{service, percent}`, `navigate` `{route}` (z. B. nach Klick auf eine
Benachrichtigung).
