# Research: Themenkanäle und Überblick

Entscheidungen K1–K16 zu [spec.md](spec.md). Was hier nicht steht, gilt aus
[001/research.md](../001-desktop-app/research.md) (R1–R19) weiter. Punkte mit **Deutung** halten fest, wie eine Stelle der
Spec gelesen wurde, die zwei Lesarten zulässt; gewählt ist jeweils die einfachere.

## K1 – Kanäle in SQLite, Vorlagen im Code

- **Entscheidung**: Tabelle `channels`; `interests.area` wird zu `interests.channel_id`. `TopicAreas.cs` liefert nur noch
  Vorlagen (`template_key` am Kanal verweist darauf). Laufzeitlogik liest Kanäle aus der Datenbank.
- **Warum**: FR-001/002 verlangen frei änderbare Kanäle; der Verweis auf die Vorlage genügt für den Themenkatalog.
- **Verworfen**: Kanäle in `settings.json` (keine Fremdschlüssel zu Meldungen und Quellen).

## K2 – Migration in zwei Schritten

- **Entscheidung**: `0007_channels.sql` legt das Schema an und übernimmt Bereiche, Themen und bewertete Meldungen in einer
  Transaktion. Die Wichtigkeit steht in `settings.json`, die SQL nicht lesen kann; `ChannelPriorityImport` übernimmt sie
  danach genau einmal (Vermerk `channel-priorities` in `seed_state`). `areaPriorities` bleibt in der Datei stehen und wird
  nicht mehr ausgewertet.
- `interests` wird neu aufgebaut (der Name ist nur noch je Kanal eindeutig, K3). Keine Tabelle verweist per Fremdschlüssel
  auf `interests`; IDs bleiben gleich, damit `interest_ids` und `applied_delta` weiter stimmen. Alle anderen Tabellen
  bekommen nur Spalten dazu.
- **Frische Installation**: `interests` ist beim Migrieren leer, dann legt die Migration keinen Kanal an; die drei
  Vorlagen-Kanäle entstehen im `DatabaseSeeder`.
- **Übernommene Bereiche ohne gewähltes Thema** werden als pausierte Kanäle angelegt. Bisher wirkte ein Bereich ohne
  gewählte Kachel nicht; aktiv würde er nach dem Update ungefragt Meldungen einordnen. Aus demselben Grund legt der Seeder
  die Vorlagen-Kanäle pausiert an, und der Abschluss der Ersteinrichtung schaltet die mit gewählten Themen ein.

## K3 – Stichworte

- **Entscheidung**: Stichworte sind die bisherigen `interests`. Namen sind je Kanal eindeutig statt global. Löschen des
  Kanals löscht seine Stichworte mit. Vorgegebene Kacheln bleiben an- und abwählbar, nicht änderbar; eigene sind frei.
- **Deutung** (FR-002 „frei änderbar“): Name, Blickwinkel, Wichtigkeit, Schwellen und Stichworte (an, ab, ergänzen) sind
  änderbar. Die Kacheltexte selbst bleiben fest, weil der Themenkatalog über ihren Namen Quellen zuordnet.

## K4 – Quellenzuordnung

- **Entscheidung**: `source_channels` (n:m). Eine Quelle ohne Zeile gilt für alle Kanäle.
- **Deutung** (Kanal löschen, Story 1.4): Die Quelle „verliert nur diese Zuordnung“. War es ihre letzte, gilt sie damit für
  alle Kanäle. Die Rückfrage nennt, wie viele Quellen das betrifft.
- Aus Vorschlägen angelegte Quellen werden dem Kanal des Vorschlags zugeordnet; schon vorhandene Quellen bleiben, wie sie sind.

## K5 – Einordnung: ein Aufruf für mehrere Kanäle

- **Entscheidung**: Ein Paket (`PREFILTER`) enthält Kandidaten mit derselben Menge erlaubter Kanäle und im Prompt genau
  diese Kanäle, je in einem `<quelle>`-Block mit Blickwinkel, Stichworten und Bewertungen. Das Modell liefert je Kandidat
  Punktzahl und Stichworte je passendem Kanal und einen Satz für den Überblick.
- **Warum**: FR-023 verlangt die Bewertung je Kanal, nicht einen Aufruf je Kanal. Bei 8 Kanälen wäre ein Aufruf je Kanal
  achtmal so teuer und SC-007 nicht zu halten.
- Der Satz gehört zur Meldung, nicht zur Einordnung; er steht an `candidates.sentence` und gilt für alle Kanäle.
- **Satz nur aus der Quelle (FR-016)**: Der Prompt verlangt es; zusätzlich verwirft die App den Satz, wenn keine Fundstelle
  mindestens 40 Zeichen Anriss hat.
- Paketgröße 40 statt 60, weil die Ausgabe je Kandidat länger wird.

## K6 – Einmal einordnen

- `candidates.scored_channel_ids` hält fest, für welche Kanäle ein Kandidat schon eingeordnet ist. Neue Fundstellen zum
  selben Thema erhöhen nur die Zahl der Quellen; neu eingeordnet wird nur, wenn durch sie ein Kanal dazukommt, für den das
  noch fehlt.
- Der Podcast-Lauf nimmt alle eingeordneten, noch nicht verwendeten und frischen Meldungen als Kandidaten (FR-020). Das
  ersetzt das frühere Nachholen mit erneuter Bewertung (R14).
- Ein neuer Kanal oder ein geänderter Blickwinkel ordnet alte Meldungen nicht neu ein (Edge Case der Spec).

## K7 – Dubletten und unabhängige Quellen

- Erkennt das Modell eine Dublette (im Paket oder gegen bereits eingeordnete frische Meldungen), wandern ihre Fundstellen
  zum Original, und `candidates.duplicate_of_candidate_id` leitet spätere Fundstellen dorthin. So nennt der Überblick alle
  Quellen einer Meldung.
- **Anbieter**: registrierbare Domain der Adresse des Fundstücks. Damit zählen Unterseiten, Konten und ein Verweis von
  Hacker News auf denselben Artikel einmal. Bei Plattformen mit eigenen Subdomains je Autor (substack.com, github.io, …)
  zählt die Subdomain. Gesperrte Fundstellen zählen nicht.

## K8 – Rangfolge im Kanal

- `rang = punktzahl × gewicht + min(15, 5 × (anbieter − 1))`. Gewicht nach `InterestWeights` aus den Stichworten des Kanals.
  Bei Gleichstand: datiert vor undatiert, dann neuer vor älter. Die Schwelle gilt für die reine Punktzahl.
- **Deutung** (Meldung ohne Datum): Für das Aktualitätsfenster zählt die erste Sichtung, wie bisher beim Nachholen. Wörtlich
  „nie zu alt“ bliebe eine undatierte Meldung bis zum Aufräumen nach 90 Tagen stehen.

## K9 – Laufart

- `runs.kind` (`PODCAST`, `OVERVIEW`). `IRunStep.AppliesTo(kind)` (Vorgabe: nur Podcast) bestimmt die Schritte; der
  Überblicks-Lauf besteht aus `PRECHECK`, `COLLECT_DIRECT`, `MERGE`, `PREFILTER`. Checkpoints, `RunLock`, Fortsetzen nach
  Neustart und Verbrauchsbuchung sind dieselben.
- Überblicks-Läufe pausieren nie: Jeder Pausengrund beendet sie. Nach dem Abo-Limit enden sie `PARTIAL` mit Hinweis
  (FR-035), ohne Netz `FAILED`. So blockieren sie keinen Termin (SC-009). Ohne Netz startet der Zeitplan sie gar nicht erst.
- Vorprüfung ohne Probeaufruf an Claude (FR-034); Anmeldung und Limit fallen beim ersten echten Aufruf auf.
- Tipps lässt der Überblicks-Lauf liegen; sie gehören der nächsten Folge.

## K10 – Zeitplan des Überblicks

- Einstellungen `overview.enabled`, `overview.days`, `overview.time` (Vorgabe täglich 05:00, Ortszeit).
- Zustandslos berechnet: Der jüngste Termin ist erledigt, wenn seitdem ein Überblicks-Lauf begann oder ein Podcast-Lauf
  begann bzw. zum Termin lief (nicht `FAILED`/`BLOCKED`). Das ergibt genau ein Nachholen und lässt den Termin bei
  gleichzeitigem Podcast-Lauf entfallen (FR-018/019). Der Podcast wird in jeder Prüfung zuerst geplant.
- Ohne bisherigen Lauf wird nichts nachgeholt; der erste Überblick kommt zum nächsten Termin oder von Hand.
- Ein fälliger Podcast-Lauf wartet, weil die minütliche Prüfung bei belegtem `RunLock` nichts startet und danach neu plant.

## K11 – Tagesobergrenze

- `overview.maxClassificationsPerDay` (Vorgabe 300, 0–5000) zählt Meldungen, die Überblicks-Läufe am laufenden Kalendertag
  (Ortszeit) eingeordnet haben (`candidates.scored_at`, `scored_run_id`). Der Rest bleibt `NEW`; der nächste Lauf (auch der
  Podcast-Lauf, ohne Obergrenze) ordnet ihn ein, solange er frisch ist.
- Reihenfolge: Meldungen aus zugeordneten Quellen vor denen aus Quellen für alle, darin die neuesten zuerst.

## K12 – Suchauftrag

- Schalter am Kanal. Im Podcast-Lauf (`COLLECT_WEB`) ein Aufruf je aktivem Kanal mit Suchauftrag, Prompt `channel-search`,
  nur `WebSearch,WebFetch`, gesperrte Domains verboten. Fundstücke tragen `findings.channel_id`, haben keine Quelle und
  werden nur in diesem Kanal eingeordnet. Letzter Erfolg und Fehler stehen am Kanal.

## K13 – Abdeckung

- Berechnet aus `findings` und `channel_items` der letzten 7 Tage, nicht gespeichert. „Geliefert“ zählt Fundstücke der
  Quelle, „über der Schwelle“ die, deren Meldung im Kanal die Mindestpunktzahl erreicht.
- „Viel Rauschen“ gilt der Quelle: mindestens 20 **eingeordnete** Meldungen, unter 5 % erreichen die Schwelle in
  irgendeinem ihrer Kanäle. Noch nicht eingeordnete zählen nicht mit, sonst gälte jede volle Warteschlange als Rauschen.
- „Still“: letztes Fundstück (sonst das Anlegen der Quelle) ist älter als 14 Tage.
- „Unversorgt“: keine eingeschaltete, nicht gesperrte Quelle für den Kanal (auch keine für alle) und kein Suchauftrag.

## K14 – Bewerten im Überblick

- Tabelle `item_ratings` je Meldung mit Kanal. Je Meldung gilt höchstens eine Bewertung: War sie schon in einer Folge,
  bewertet der Überblick das Folgenthema; wird ein Folgenthema bewertet, dessen Meldung eine Überblicks-Bewertung hat, wird
  diese zurückgenommen. Gewichte und Gründe wirken wie bisher (FR-022).
- „Als Tipp vormerken“ legt einen Tipp mit der Adresse der ersten Fundstelle an; über den Themenschlüssel findet er im
  Podcast-Lauf zur selben Meldung.

## K15 – Auswahl der Folge

- Vertieft: Tipps, dann Showcases (wie R14), dann je Runde ein Platz je Kanal, wichtige zuerst, sonst nach stärkster
  Meldung, bis Kontingent (0/1/2) und `maxTopics` erreicht sind. Tipps und Showcases zählen auf das Kontingent ihres Kanals.
  Ein Auffüllen darüber hinaus gibt es nicht mehr (FR-027). Die Regel „höchstens zwei je Hauptthema“ entfällt, das Kontingent
  erfüllt sie.
- **Deutung** (Story 4.3): Die zweite vertiefte Meldung wichtiger Kanäle kommt erst nach der ersten der normalen, sonst
  belegten drei wichtige Kanäle alle sechs Plätze.
- Eine Meldung in mehreren Kanälen gehört in der Folge zu dem mit dem höchsten Rang × Wichtigkeitsfaktor.
- Kurzmeldungen: nur Meldungen mit Satz. Reihenfolge: je eine für wichtige und normale Kanäle ohne vertiefte Meldung, dann
  weitere der wichtigen, der normalen, zuletzt die der weniger wichtigen. Platzbedarf 600 Zeichen je vertiefter, 180 je
  Kurzmeldung; Kurzmeldungen belegen höchstens 40 % des Budgets, solange es vertiefte gibt.
- **Folge für wenige Kanäle**: Mit einem einzigen normalen Kanal hat eine Folge nur noch eine vertiefte Meldung plus
  Showcases und Kurzmeldungen. Das folgt aus FR-027; mehr Tiefe gibt es über „wichtig“.

- **Kurzfolge**: `SHORT` heißt höchstens zwei vertiefte Meldungen, unabhängig von den Kurzmeldungen. Ein Tipp, der nicht mehr
  passt, wird keine Kurzmeldung, sondern bleibt wie bisher liegen.
- **Reihenfolge**: Tipp-Block ohne Kanal, dann Kanäle nach Wichtigkeit, bei gleicher zuerst solche mit vertiefter Meldung.
  Hauptthema ist die erste vertiefte Meldung; nur aus Kurzmeldungen besteht eine Folge ohne Hauptthema.
- „Diesmal fehlten“ nennt nur Kanäle mit Meldungen über der Schwelle, die keinen Platz fanden.

## K16 – Oberfläche

- Neuer Reiter „Überblick“ (`#/digest`) neben „Übersicht“ (`#/overview`). Die Themen-Ansicht zeigt Kanäle statt Bereiche;
  die Quellen-Ansicht bekommt Zuordnung je Kachel und den Abschnitt „Abdeckung“. Ab 8 Kanälen hat der Überblick eine
  Sprungliste, ab 20 sind die Kanäle eingeklappt.
