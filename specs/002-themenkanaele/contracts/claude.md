# Vertrag: Claude-Aufrufe

Ergänzt [001/contracts/claude-aufruf.md](../../001-desktop-app/contracts/claude-aufruf.md). Alle Regeln dort gelten:
lokaler Prozess, fester Prompt, JSON-Schema, keine Bash-/Write-/Edit-Tools, Fremd- und Nutzertext in `<quelle>`.

| Prompt | Modell | Tools | Eingaben |
|---|---|---|---|
| `prefilter` (v4) | `models.prefilter` | keine | Kanäle je `<quelle id="channel:<id>">`, eingeordnete Meldungen, behandelte Themen, Kandidaten |
| `channel-search` (v1, neu) | `models.webSearch` | `WebSearch,WebFetch` | Kanal in `<quelle>`, Beginn des Fensters; gesperrte Domains verboten |
| `analyze` (v6) | `models.analyze` | `WebSearch,WebFetch` | Profil nur des Kanals der Meldung |
| `script` (v5) | `models.script` | keine | Blöcke je Kanal mit vertieften Meldungen und Kurzmeldungen |
| `source-suggest` | `models.webSearch` | `WebSearch,WebFetch` | Profil aus den Kanälen |

`prefilter` liefert je Kandidat `id`, `kind`, `channels: [{channelId, score, interestIds}]` und optional `sentence`,
`duplicateOfId`, `updateOfCoveredId`. Die App verwirft unbekannte und nicht erlaubte Kanäle, fremde Stichworte und Sätze
ohne Grundlage (research.md › K5).
