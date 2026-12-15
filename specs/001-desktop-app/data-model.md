# Data Model: Mitschnitt (Phase 1)

Speicherorte siehe [plan.md › Technical Context](plan.md). SQLite-Tabellen in `mitschnitt.db`
(Migrationen `Storage/Migrations/NNNN_name.sql`, Tabelle `schema_version`), Skalare in
`settings.json` ([contracts/settings.schema.json](contracts/settings.schema.json)), Schlüssel in
`secrets.dat` (DPAPI). Zeitstempel als UTC-ISO-8601-Text, IDs als `INTEGER PRIMARY KEY`.

## Tabellen

Themenkanäle (`channels`, `source_channels`, `channel_items`, `item_ratings`) und die Spalten aus Migration `0007` beschreibt
[002/data-model.md](../002-themenkanaele/data-model.md).

### `sources` – Quelle
| Feld | Typ | Regeln |
|---|---|---|
| id | int | |
| type | text | `HN_STORIES`, `HN_SHOW`, `GITHUB_SEARCH`, `YOUTUBE_CHANNEL`, `FEED`, `PAGE_WATCH`, `REDDIT`, `X_ACCOUNT`, `X_SEARCH` |
| value | text | Subreddit-Name, Kanal-ID, Feed-URL, Account ohne `@`, Suchanfrage, Mindestpunkte; beim privaten Feed (`FEED`, bezahlter Newsletter) nur der Verweis `privat:<id>`, die Adresse liegt im Schlüsselspeicher unter `feed:<id>` (research.md › R17) |
| label | text? | Anzeigename |
| is_showcase_source | bool | GitHub-Suche, Show HN, X-Suche „built with“ – Fundstücke vorab als Showcase-Kandidat markiert |
| enabled | bool | |
| cursor | text? | JSON je Typ (z. B. `{"since":…,"seen":[…]}`, `{"userId":…,"sinceId":…}`) |
| last_fetched_at, last_error | text? | |
| created_at, last_success_at | text? | angelegt, letzter erfolgreicher Abruf (Migration `0007`); Grundlage der Abdeckung |
- Eindeutig: (`type`, `value`); beim Anlegen und Übernehmen gilt zusätzlich der bereinigte Wert ohne Groß-/Kleinschreibung
  als Dublette (`SourceKey`).
- Keine Startquellen: Quellen entstehen nur aus Nutzeraktionen (Hinzufügen, übernommene Vorschläge aus dem Themenkatalog,
  research.md › R16). Installationen vor dieser Änderung behalten die damals angelegten Quellen (R14).
- Startwerte (`interests`, `pronunciations`) legt `DatabaseSeeder` beim ersten Start genau einmal an;
  der Vermerk steht in `seed_state (name, applied_at)` (vom Seeder angelegt, kein Teil der Migrationen), sodass
  Löschungen des Nutzers nie rückgängig gemacht werden.

### Katalogeintrag (Themenkatalog, keine Tabelle)
Eingebettete Datei `src/Mitschnitt.Core/Interests/source-catalog.json` (`{version, entries[]}`), geladen von
`SourceCatalogData` (research.md › R16).
| Feld | Typ | Regeln |
|---|---|---|
| area | text | Schlüssel der Vorlage aus `TopicAreas` (`ki`, `tech`, `agrar`), bei Kanälen `template_key` |
| tiles | text[] | Kacheln des Bereichs; leer = allgemeine Quelle des Bereichs |
| type, value | text | wie `sources.type`/`value`; `value` steht bereinigt (`SourceValidator.NormalizeValue` ändert ihn nicht) |
| label | text | Anzeigename |
| access | text | `free`, `partial` (teilweise Bezahlschranke), `paid` |
| reason | text | kurze Begründung |
| showcase | bool? | Showcase-Voreinstellung beim Übernehmen |
| checked | bool? | Adresse vor der Aufnahme abgerufen; sonst „ungeprüft“ |
- Beim Laden geprüft: bekannter Bereich und bekannte Kacheln, gültiger Typ und Wert, keine Dublette je Bereich, jede Kachel
  hat mindestens einen eigenen Eintrag. Dieselbe Quelle darf in mehreren Bereichen stehen.

### `findings` – Fundstück
| Feld | Typ | Regeln |
|---|---|---|
| id | int | |
| source_id | int? | null bei Tipps |
| external_id | text | eindeutig je Quelle |
| url, title, text | text | `text` ≤ 4.000 Zeichen |
| author | text? | |
| published_at | text? | ohne Datum: nie „zu alt“ |
| engagement | int? | Punkte, Sterne, Likes+Reposts |
| fetch_path | text | `DIRECT`, `WEB_SEARCH`, `X_API`, `REDDIT_API`, `TIP` |
| image_url | text? | |
| candidate_id | int? | |
| first_seen_at | text | Löschung nach 90 Tagen (außer an Folgen gebundene) |
- Eindeutig: (`ifnull(source_id, 0)`, `external_id`) – Tipps ohne Quelle teilen sich einen Namensraum.

### `candidates` – Kandidat
| Feld | Typ | Regeln |
|---|---|---|
| id | int | |
| topic_key | text | eindeutig; Update: `key#u<runId>` |
| run_id | int | Lauf, in dem er entstand |
| kind | text | `TOOL`, `MODEL`, `RESEARCH`, `ANNOUNCEMENT`, `SHOWCASE`, `OTHER` |
| origin | text | `AUTO`, `TIP` |
| score | int? | höchste Punktzahl über alle Kanäle; je Kanal in `channel_items` |
| interest_ids | text | JSON-Liste über alle Kanäle |
| sentence | text? | belegter Satz für Überblick und Kurzmeldung |
| scored_at, scored_run_id, scored_channel_ids, duplicate_of_candidate_id | | wann, von welchem Lauf und für welche Kanäle eingeordnet; Dublette von |
| update_of_candidate_id | int? | |
| status | text | `NEW` → `SCORED` / `REJECTED` → `SELECTED` / `DROPPED` → `COVERED` |
| reject_reason | text? | |

### `tips` – Tipp
| Feld | Typ | Regeln |
|---|---|---|
| id, url, note? | | URL absolut `http(s)`, sonst abgelehnt |
| status | text | `OPEN` → `TAKEN` (mit `episode_id`) / `REJECTED` (mit `reason`); `OPEN` löschbar |
| created_at | text | |

### `interests` – Interessenthema
| Feld | Typ | Regeln |
|---|---|---|
| id, name, description? | | Name je Kanal eindeutig |
| channel_id | int | Themenkanal |
| predefined | bool | Seed-Kacheln |
| selected | bool | Ersteinrichtung: mind. 3 |
| weight | real | 0,2–2,0, Start 1,0 |

### `ratings` – Bewertung
| Feld | Typ | Regeln |
|---|---|---|
| episode_topic_id | int | eindeutig (letzte gilt) |
| value | text | `UP`, `DOWN` |
| reason | text? | nur zu `DOWN`, ≤ 300 Zeichen: Grund des Hörers; geht ins Vorsortieren, mit Grund kein Gewichtsabzug (Migration 0006) |
| applied_delta | text | JSON je Interesse, um Änderungen zurückzunehmen |
| rated_at | text | |

### `projects` – Projekt
| Feld | Typ | Regeln |
|---|---|---|
| id, name | | |
| path | text | absoluter lokaler Ordner, eindeutig |
| enabled | bool | |
| brief | text? | JSON `{purpose, stack, structure, openIssues[≤8]}`, ≤ 6.000 Zeichen |
| notes | text? | vom Nutzer, bleibt bei Aktualisierung |
| brief_status | text | `PENDING`, `READY`, `STALE` (Ordner fehlt/unlesbar), `FAILED` |
| brief_updated_at, snapshot_hash | text? | letzte Aktualisierung bzw. letzter Versuch (auch bei `STALE`/`FAILED`); fällig wöchentlich, beim Eintragen und auf Wunsch; ohne Hash-Änderung kein neuer Claude-Aufruf. Prompt `Prompts/brief.md`, Schema `Prompts/Schemas/brief.schema.json`; `stack` ist ein Text; zu lange Steckbriefe verlieren `openIssues` von hinten |
- Entfernen löscht Steckbrief und Notizen; bestehende Vorschläge in Folgen bleiben (Spec US3/5).

### `runs` – Lauf
| Feld | Typ | Regeln |
|---|---|---|
| id | int | |
| kind | text | `PODCAST` (Vorgabe), `OVERVIEW` |
| trigger | text | `SCHEDULED`, `CATCH_UP`, `MANUAL` |
| scheduled_for | text? | Termin, zu dem er gehört |
| collect_since | text | Ende des vorigen Laufs bzw. Aktualitätsfenster |
| status | text | `RUNNING`, `PAUSED` (Abo-Limit/Netz), `SUCCEEDED`, `PARTIAL`, `NOTHING`, `FAILED`, `BLOCKED` (Claude nicht nutzbar) |
| started_at, finished_at | text | |
| claude_cli_version, claude_profile | text | SC-012 |
| notes | text | JSON-Liste Hinweise (ausgefallene Quellen, Ersatzstimme, …) |
- Höchstens ein Lauf mit `RUNNING`/`PAUSED` (partieller Unique-Index).

### `run_steps` – Checkpoint
| Feld | Typ | Regeln |
|---|---|---|
| run_id, step, item_key | | eindeutig; `item_key` `""` für ganze Schritte, sonst z. B. `source:12`, `topic:3`, `chunk:2` |
| status | text | `PENDING` → `RUNNING` → `DONE` / `SKIPPED` / `FAILED`; `RUNNING` → `PAUSED` → `RUNNING` |
| output | text? | JSON-Ergebnis (Wiederverwendung bei Fortsetzung); ein Schritt kann es vorher prüfen, `chunk:<n>` z. B. über die Prüfsumme `hash` des gesendeten Texts |
| error | text? | verständliche Ursache |
| attempts | int | |
| started_at, finished_at | text? | |

### `claude_calls` – Claude-Verbrauch
`run_id?`, `step`, `item_key`, `model`, `input_tokens`, `output_tokens`, `cache_read_tokens`,
`cache_creation_tokens`, `web_searches`, `web_fetches`, `reported_cost_usd`, `duration_ms`,
`num_turns`, `outcome` (`OK`, `SCHEMA_ERROR`, `AUTH`, `USAGE_LIMIT`, `TIMEOUT`, `ERROR`), `at`.

### `usage_ledger` – kostenpflichtige Dienste
`service` (`ELEVENLABS`, `X_API`), `month` (`YYYY-MM`, Ortszeit), `amount` (Credits bzw. USD),
`kind` (`RESERVED`, `BOOKED`, `RELEASED`), `run_id?`, `detail`, `at`. Monatsverbrauch =
Summe `BOOKED` + offene `RESERVED`; eine Vormerkung wird durch eine `RELEASED`-Zeile mit gleichem Betrag
geschlossen (Summe `BOOKED` + `RESERVED` − `RELEASED`). Warnung bei ≥ 80 % einmal je Monat und Dienst: fällig ist sie bei der
`BOOKED`-Zeile, mit der der Verbrauch die Schwelle im Monat erstmals erreicht; Vormerkungen allein lösen keine Warnung aus.
Das Limit wird beim Vormerken durchgesetzt (`Core/Usage/UsageLedger`).

### `episodes` – Folge
| Feld | Typ | Regeln |
|---|---|---|
| id, run_id | int | eine Folge je Lauf |
| kind | text | `FULL`, `SHORT` (≤ 2 vertiefte Meldungen), `NOTHING` (Flaute, keine Audio) |
| title, hook | text | |
| script | text | JSON `{dialogue:[{speaker:"A"|"B", text}], closing:[{text}]?}` |
| audio_file | text? | relativer Pfad unter `media/` |
| audio_voice | text? | `ELEVENLABS`, `WINDOWS`, null (nur Text) |
| duration_seconds | int? | |
| export_path, export_status | text? | `EXPORTED`, `FAILED` (Grund in `notes`) |
| notes | text? | Hinweise zur Folge, z. B. Exportfehler |
| created_at | text | |

### `episode_topics` – Themenbeitrag
`episode_id`, `candidate_id`, `position`, `is_main`, `is_showcase`, `is_update` (mit
`update_of_episode_id`), `is_tip`, `title`, `summary` (3–6 Sätze), `facts` (JSON `[{text, sourceUrl}]`,
mind. 1, sonst Thema verworfen), `background` (JSON `[{question, answer, sourceUrl}]`, ≤ 4, belegter
Hintergrund aus allgemeinen Quellen, getrennt von `facts` und `source_urls`; Migration `0005`; ältere Beiträge `[]`; gesperrte Domains werden aussortiert),
`open_questions` (JSON, nur was weder Quellen noch Hintergrund klären), `links` (JSON `[{type, url, label}]`, ≤ 4,
Typen `REPO`, `DEMO`, `DOCS`, `ARTICLE`, `VIDEO`, `OTHER`), `source_urls` (JSON, alle Fundstellen),
`image_url?`, `suggestion?` (JSON `{projectId, projectName, area, idea, benefit}`), `channel_id?`, `channel_name?`,
`depth` (`DEEP`, `BRIEF`). Eine Kurzmeldung (`BRIEF`) trägt in `summary` den belegten Satz und in `source_urls` bis zu drei
Fundstellen; Analyse und Einsatzvorschlag bleiben leer.

### `pronunciations` – Aussprache
`term` (eindeutig, Groß-/Kleinschreibung beachtet), `spoken`, `enabled`.

### `source_blocks` – Sperre (Migration `0004`, spec.md › FR-059)
| Feld | Typ | Regeln |
|---|---|---|
| id | int | |
| kind | text | `DOMAIN`, `X_ACCOUNT`, `SUBREDDIT`, `GITHUB_OWNER` |
| value | text | normalisiert (`SourceBlockNormalizer`): Domain ohne Schema, Port, Pfad, `www.` und Schlusspunkt, kleingeschrieben, IDN als Punycode, mindestens ein Punkt; Konten ohne `@`/`r/`, kleingeschrieben; Adressen wie `https://x.com/<h>` werden angenommen |
| created_at | text | |
- Eindeutig: (`kind`, `value`). Gilt global für alle Themenkanäle.
- Abgleich (`SourceBlocklist`): Eine Domain trifft sich und alle Unterdomains (`beispiel.de` trifft `news.beispiel.de`,
  nicht `xbeispiel.de`); Konten werden auch aus Adressen gelesen (`reddit.com/r/<s>`, `x.com|twitter.com/<h>`,
  `github.com/<o>`). Eine Quelle ist gesperrt über ihr Konto (Reddit, X-Account), die Domain ihrer Adresse (Feed,
  Seitenbeobachtung) oder die Domain ihres Dienstes (`reddit.com`, `x.com`/`twitter.com`, `github.com`, `youtube.com`,
  `news.ycombinator.com`). Ein Fundstück ist gesperrt über seine `url`, seine Quelle, bei X den Absender, bei der
  GitHub-Suche den Owner und bei Reddit und X die Links im `text`. Kurzlinks werden nicht aufgelöst (research.md › R19).

## Zustandsübergänge

```text
Lauf:     RUNNING ──► SUCCEEDED | PARTIAL | NOTHING | FAILED
             ▲  │
             │  ▼
           PAUSED (Abo-Limit, kein Netz; Wiederaufnahme automatisch)
          BLOCKED (vor Start: Claude fehlt/nicht angemeldet; kein Lauf-Inhalt)

Kandidat: NEW ─prefilter─► SCORED ─select─► SELECTED ─analyze ok─► COVERED (nach Abschluss)
           │                 │                 └─analyze usable:false─► DROPPED
           └─► REJECTED      └─► (nicht gewählt, bleibt SCORED; mit Fundstück im Aktualitätsfenster nimmt MERGE ihn im
                                  nächsten Podcast-Lauf ohne neue Bewertung mit, sonst verfällt er mit den Fundstücken)

Tipp:     OPEN ─► TAKEN | REJECTED (auch sofort in MERGE, wenn die Adresse gesperrt ist)
Projekt-Steckbrief: PENDING ─► READY ⇄ STALE | FAILED
```

`PARTIAL` = Folge entstanden, aber mit Hinweisen (Quelle ausgefallen, Ersatzstimme, Export
fehlgeschlagen, Themen verworfen). `NOTHING` = Flaute-Eintrag. `FAILED` = keine Folge (alle Quellen
aus, Schritt endgültig fehlgeschlagen).

## Einstellungen (`settings.json`, Schema-Version 1)

`enabled` (Hauptschalter), `autostart`, `cassette3d true` (Kassettenansicht 3D oder 2D), `materialMode false` (Material-Ansicht der 3D-Kassette), `schedule {days[], time "06:00", leadMinutes 60}`,
`freshnessDays 7`, `maxTopics 6`, `showcaseSlots 2`, `maxBriefs 3`, `overview {enabled true, time "05:00", days[] alle,
maxItems 10, maxClassificationsPerDay 300}`, `areaPriorities {}` (Altbestand; wird einmalig nach `channels.priority`
übernommen und danach nicht mehr ausgewertet), `minScore 60`,
`maxDialogueSeconds 360`,
`maxClosingSeconds 60`, `maxEpisodeChars 6200`, `models {prefilter "haiku", webSearch "sonnet",
analyze "sonnet", suggest "sonnet", brief "sonnet", script "opus"}` (Auswahl selbst ist regelbasiert,
das große Modell schreibt das Skript), `claude {profile
"standard"|Profilname, executablePath?}`, `speech {provider "elevenlabs"|"windows", voiceA, voiceB,
style "lively"|"natural"|"neutral", windowsVoiceA?, windowsVoiceB?}`, `outputFolder`,
`limits {elevenLabsCreditsPerMonth 56000, xUsdPerMonth 10, warnAtPercent 80}`,
`xApi {maxPostsPerSource 50, maxPostsPerRun 200}`, `telegram {enabled false, chatId?, chatName?, sendAudio true,
sendReport true}` (Bot-Token im Schlüsselspeicher, `chatId`/`chatName` setzt nur das Verbinden), `onboardingCompleted`.

Validierung: mind. ein Wochentag; `time` HH:mm; `leadMinutes` 0–240; `showcaseSlots ≤ maxTopics`;
`maxTopics` 1–10; Limits ≥ 0; `outputFolder` existiert oder ist leer (dann kein Export); jedes Modell in `models`
angegeben; bei `speech.provider` `elevenlabs` beide Stimmen angegeben; bei eingeschaltetem `telegram` mindestens
`sendAudio` oder `sendReport`.
