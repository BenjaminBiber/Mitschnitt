# Datenmodell: Themenkanäle und Überblick

Ergänzt [001/data-model.md](../001-desktop-app/data-model.md). Migrationen `0007_channels.sql` ff.

## channels – Themenkanal

| Spalte | Typ | Regel |
|---|---|---|
| id | INTEGER PK | |
| name | TEXT | Pflicht, höchstens 60 Zeichen, eindeutig ohne Groß-/Kleinschreibung |
| perspective | TEXT | Blickwinkel, höchstens 600 Zeichen, darf fehlen |
| template_key | TEXT | `ki`, `tech`, `agrar` oder null |
| priority | TEXT | `LOW`, `NORMAL` (Vorgabe), `HIGH` |
| active | INTEGER | 0 = pausiert |
| position | INTEGER | Anzeigereihenfolge |
| min_score | INTEGER | 0–100; null = allgemeine Einstellung |
| freshness_days | INTEGER | 1–30; null = allgemeine Einstellung |
| max_overview_items | INTEGER | 1–50; null = `overview.maxItems` |
| max_briefs | INTEGER | 0–10; null = `maxBriefs` |
| search_enabled | INTEGER | Suchauftrag, Vorgabe 0 |
| search_last_success_at, search_last_error | TEXT | Ergebnis des letzten Suchauftrags |
| created_at | TEXT | |

Zustände: aktiv ⇄ pausiert; Löschen entfernt Stichworte, Quellenzuordnungen und Kanalmeldungen. Quellen, Meldungen,
Bewertungen und Folgen bleiben.

## interests – Stichwort

`area` entfällt, dafür `channel_id` (→ channels, `ON DELETE CASCADE`). Eindeutig ist `(channel_id, name)` ohne
Groß-/Kleinschreibung; das prüft die App, weil Altbestände abweichen können. Alles andere wie bisher.

## source_channels – Quellenzuordnung

`(source_id, channel_id)` als Schlüssel, beide `ON DELETE CASCADE`. Keine Zeile = für alle Kanäle.

## channel_items – Kanalmeldung

| Spalte | Regel |
|---|---|
| channel_id, candidate_id | zusammen eindeutig, beide `ON DELETE CASCADE` |
| score | 0–100 |
| interest_ids | JSON-Liste der Stichworte dieses Kanals |
| scored_at | Zeitpunkt der Einordnung |

Passt eine Meldung nicht zu einem Kanal, gibt es keine Zeile. Zahl unabhängiger Quellen und Rang werden beim Lesen
berechnet (research.md › K7, K8).

## item_ratings – Bewertung im Überblick

`candidate_id` (eindeutig, `ON DELETE CASCADE`), `channel_id` (`ON DELETE SET NULL`), `title`, `value`, `reason` (≤ 300),
`applied_delta`, `rated_at` – Bedeutung wie in `ratings`.

## Ergänzte Spalten

| Tabelle | Spalte | Bedeutung |
|---|---|---|
| runs | kind | `PODCAST` (Vorgabe) oder `OVERVIEW` |
| candidates | sentence | Satz für den Überblick oder null |
| candidates | scored_at, scored_run_id | letzte Einordnung, für die Tagesobergrenze |
| candidates | scored_channel_ids | JSON, für welche Kanäle eingeordnet wurde |
| candidates | duplicate_of_candidate_id | Original einer Dublette |
| findings | channel_id | Kanal des Suchauftrags |
| sources | created_at | Anlagezeit; null bei Beständen |
| sources | last_success_at | letzter erfolgreicher Abruf |
| episode_topics | channel_id, channel_name | Kanal; der Name überlebt das Löschen |
| episode_topics | depth | `DEEP` (Vorgabe) oder `BRIEF` |
| episodes | missing_channels | JSON, Namen aktiver Kanäle mit Meldungen über der Schwelle, die keinen Platz fanden |

## Einstellungen (settings.json)

- `overview`: `enabled` (true), `days` (alle), `time` („05:00“), `maxClassificationsPerDay` (300, 0–5000), `maxItems` (10, 1–50)
- `maxBriefs` (3, 0–10)
- `areaPriorities`: nur noch Altbestand, wird einmalig übernommen

Die Schema-Version bleibt 1; alle neuen Felder haben Vorgaben.

## Übernahme eines Bestands

| Bisher | Jetzt |
|---|---|
| Bereich `ki`, `tech`, `agrar` | Kanal mit Vorlagenname und -blickwinkel; pausiert, wenn kein Thema gewählt ist |
| Kachel, eigenes Thema mit Bereich | Stichwort dieses Kanals, Auswahl und Gewicht unverändert |
| eigenes Thema ohne Bereich | Stichwort im Kanal „Weitere Themen“ (nur angelegt, wenn es solche gibt) |
| `areaPriorities` | `channels.priority` |
| bewerteter Kandidat mit `interest_ids` | je Kanal der Stichworte eine Kanalmeldung mit derselben Punktzahl |
| Quelle | bleibt ohne Zuordnung, also für alle Kanäle |
| Bewertung, Folge, Folgenthema | unverändert, `depth = DEEP`, ohne Kanal |
