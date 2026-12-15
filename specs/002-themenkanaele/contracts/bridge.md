# Vertrag: Bridge-Befehle für Kanäle und Überblick

Ergänzt [001/contracts/webview-bridge.md](../../001-desktop-app/contracts/webview-bridge.md); Aufbau, Fehlercodes und
Regeln wie dort.

## Kanäle

| Befehl | Nutzdaten | Antwort |
|---|---|---|
| `channels.list` | – | `{items: Channel[], templates: [{key, name, description, exists}]}` |
| `channels.add` | `{name, perspective?, templateKey?}` | `{item}`; mit `templateKey` gelten Name, Blickwinkel und Kacheln der Vorlage |
| `channels.update` | `{id, name, perspective, minScore, freshnessDays, maxOverviewItems, maxBriefs, searchEnabled}` | `{item}`; null = allgemeine Einstellung |
| `channels.setPriority` | `{id, priority}` | `{item}` |
| `channels.setActive` | `{id, active}` | `{item}` |
| `channels.setSources` | `{id, sourceIds}` | `{item}`; ordnet genau diese Quellen zu |
| `channels.delete` | `{id}` | `{}` |

`Channel`: `{id, name, perspective, templateKey, priority, active, minScore, freshnessDays, maxOverviewItems, maxBriefs,
searchEnabled, sourceCount, assignedSourceIds, soleSourceCount, unsupplied, suggestTotal, suggestMissing}`.
`soleSourceCount` ist die Zahl der Quellen, die nur diesem Kanal gehören.

Fehler: `VALIDATION` (Name leer, zu lang, doppelt; Werte außerhalb der Grenzen), `NOT_FOUND`.

## Geänderte Befehle

- `interests.list`: `{items, channels}`; jedes Thema trägt `channelId` statt `area`. `interests.add` und `interests.update`
  nehmen `channelId` (Pflicht beim Anlegen). `interests.setAreaPriority` entfällt.
- `sources.list`: jede Quelle trägt `channelIds` (leer = für alle). `sources.setChannels` `{id, channelIds}` → Quelle.
- `sources.add`, `sources.addPrivateFeed`: optional `channelIds`. `sources.addMany`: je Eintrag optional `channelIds`.
- `sources.suggestions`: optional `channelId` statt `area`; jeder Vorschlag trägt `channelIds`.
- `sources.suggestWithClaude`: optional `channelId`; der Vorschlag trägt ihn in `channelIds`.
- `sources.coverage` → `{days, channels: [{id, name, active, unsupplied, rows}]}` mit `rows`:
  `{sourceId, name, type, forAll, delivered, aboveThreshold, lastSuccessAt, lastError, flags}`; `sourceId` null beim
  Suchauftrag; `flags` aus `SILENT`, `NOISY`, `ERROR`, `OFF`, `BLOCKED`.
- `status.get`: `lastRun` meint den letzten Podcast-Lauf; dazu `activeChannels` und
  `overview {enabled, updatedAt, nextRunAt, pending, lastRun}`. `activeRun` trägt `kind`.
- `run.progress`, `run.finished`: zusätzlich `kind`.
- `runs.get`: zusätzlich `kind`.
- `episodes.get`: Themen tragen `channelId`, `channelName`, `depth`; die Folge `missingChannels`.
- `usage.month`: jeder Lauf trägt `kind`; `claude.byKind` `[{kind, runs, calls, inputTokens, outputTokens, webSearches,
  reportedCostUsd, durationMs}]`; `kind` null für Aufrufe außerhalb eines Laufs.

## Überblick

| Befehl | Nutzdaten | Antwort |
|---|---|---|
| `overview.get` | – | `{updatedAt, pending, enabled, nextRunAt, channels}` |
| `overview.start` | – | `{started: true}`; `CONFLICT`, solange ein Lauf aktiv ist |
| `overview.rate` | `{candidateId, channelId, value, reason?}` | `{candidateId, rating, ratingReason}` |
| `overview.tip` | `{candidateId}` | `{item}` (Tipp); `CONFLICT`, wenn die Adresse schon als offener Tipp vorliegt |

`channels[]`: `{id, name, active, unsupplied, total, items}`. `items[]`: `{candidateId, title, sentence, url, date, dated,
sources: [{label, url}], providerCount, isUpdate, episodeId, episodeTitle, rating, ratingReason, tipped}`, in Rangfolge,
gekürzt auf die Höchstzahl des Kanals. `total` zählt vor dem Kürzen.
