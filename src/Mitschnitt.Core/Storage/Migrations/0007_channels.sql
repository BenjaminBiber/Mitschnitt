-- Themenkanäle (specs/002-themenkanaele/data-model.md): die fest eingebauten Themenbereiche werden zu Kanälen,
-- Themen zu Stichworten eines Kanals, bewertete Kandidaten zu Kanalmeldungen. Die Wichtigkeit der Bereiche steht in
-- settings.json; ChannelPriorityImport übernimmt sie nach dieser Migration einmalig.
CREATE TABLE channels (
    id                     INTEGER PRIMARY KEY AUTOINCREMENT, -- gelöschte IDs nie neu vergeben (scored_channel_ids)
    name                   TEXT    NOT NULL UNIQUE COLLATE NOCASE,
    perspective            TEXT,
    template_key           TEXT,
    priority               TEXT    NOT NULL DEFAULT 'NORMAL' CHECK (priority IN ('LOW', 'NORMAL', 'HIGH')),
    active                 INTEGER NOT NULL DEFAULT 1,
    position               INTEGER NOT NULL,
    min_score              INTEGER CHECK (min_score BETWEEN 0 AND 100),
    freshness_days         INTEGER CHECK (freshness_days BETWEEN 1 AND 30),
    max_overview_items     INTEGER CHECK (max_overview_items BETWEEN 1 AND 50),
    max_briefs             INTEGER CHECK (max_briefs BETWEEN 0 AND 10),
    search_enabled         INTEGER NOT NULL DEFAULT 0,
    search_last_success_at TEXT,
    search_last_error      TEXT,
    created_at             TEXT    NOT NULL
);

-- Nur bestehende Installationen haben hier schon Themen; bei einer neuen legt der DatabaseSeeder die Vorlagen an.
-- Ein Bereich ohne gewähltes Thema wirkte bisher nicht und wird deshalb pausiert übernommen.
WITH templates (position, key, name, perspective) AS (VALUES
    (1, 'ki', 'KI', 'Der Hörer ist Entwickler und nutzt KI-Werkzeuge täglich. Ihn interessiert, was er selbst ausprobieren oder in eigene Projekte einbauen kann.'),
    (2, 'tech', 'Tech', 'Der Hörer ist technisch versiert und arbeitet als Softwareentwickler. Ihn interessieren Neuerungen, die seine Arbeit oder seine Geräte betreffen, nicht Börsen- oder Personalmeldungen.'),
    (3, 'agrar', 'Landwirtschaft', 'Der Hörer hat mit landwirtschaftlichen Betrieben in Deutschland zu tun. Ihn interessiert, was sich für die Praxis auf dem Betrieb ändert: Technik, Preise, Regeln und Förderung.'))
INSERT INTO channels (name, perspective, template_key, active, position, created_at)
SELECT t.name, t.perspective, t.key,
       EXISTS (SELECT 1 FROM interests i WHERE i.area = t.key AND i.selected = 1),
       t.position, strftime('%Y-%m-%dT%H:%M:%fZ', 'now')
FROM templates t
WHERE EXISTS (SELECT 1 FROM interests)
ORDER BY t.position;

INSERT INTO channels (name, active, position, created_at)
SELECT 'Weitere Themen', max(selected), 4, strftime('%Y-%m-%dT%H:%M:%fZ', 'now')
FROM interests
WHERE area IS NULL OR area NOT IN ('ki', 'tech', 'agrar')
HAVING count(*) > 0;

-- Keine Tabelle verweist per Fremdschlüssel auf interests; die IDs bleiben gleich, weil interest_ids und
-- applied_delta sie als JSON enthalten.
CREATE TABLE interests_by_channel (
    id          INTEGER PRIMARY KEY,
    channel_id  INTEGER NOT NULL REFERENCES channels (id) ON DELETE CASCADE,
    name        TEXT    NOT NULL,
    description TEXT,
    predefined  INTEGER NOT NULL DEFAULT 0,
    selected    INTEGER NOT NULL DEFAULT 0,
    weight      REAL    NOT NULL DEFAULT 1.0 CHECK (weight BETWEEN 0.2 AND 2.0),
    UNIQUE (channel_id, name)
);

INSERT INTO interests_by_channel (id, channel_id, name, description, predefined, selected, weight)
SELECT i.id,
       coalesce((SELECT c.id FROM channels c WHERE c.template_key = i.area), (SELECT c.id FROM channels c WHERE c.template_key IS NULL)),
       i.name, i.description, i.predefined, i.selected, i.weight
FROM interests i;

DROP TABLE interests;
ALTER TABLE interests_by_channel RENAME TO interests;

-- Keine Zeile = die Quelle gilt für alle Kanäle.
CREATE TABLE source_channels (
    source_id  INTEGER NOT NULL REFERENCES sources (id) ON DELETE CASCADE,
    channel_id INTEGER NOT NULL REFERENCES channels (id) ON DELETE CASCADE,
    PRIMARY KEY (source_id, channel_id)
);

CREATE INDEX ix_source_channels_channel_id ON source_channels (channel_id);

ALTER TABLE sources ADD COLUMN created_at TEXT;
ALTER TABLE sources ADD COLUMN last_success_at TEXT;
UPDATE sources SET last_success_at = last_fetched_at WHERE last_error IS NULL;

ALTER TABLE findings ADD COLUMN channel_id INTEGER REFERENCES channels (id) ON DELETE SET NULL;

ALTER TABLE runs ADD COLUMN kind TEXT NOT NULL DEFAULT 'PODCAST' CHECK (kind IN ('PODCAST', 'OVERVIEW'));

ALTER TABLE candidates ADD COLUMN sentence TEXT;
ALTER TABLE candidates ADD COLUMN scored_at TEXT;
ALTER TABLE candidates ADD COLUMN scored_run_id INTEGER;
ALTER TABLE candidates ADD COLUMN scored_channel_ids TEXT NOT NULL DEFAULT '[]';
ALTER TABLE candidates ADD COLUMN duplicate_of_candidate_id INTEGER REFERENCES candidates (id) ON DELETE SET NULL;
CREATE INDEX ix_candidates_scored_at ON candidates (scored_at);

CREATE TABLE channel_items (
    id           INTEGER PRIMARY KEY,
    channel_id   INTEGER NOT NULL REFERENCES channels (id) ON DELETE CASCADE,
    candidate_id INTEGER NOT NULL REFERENCES candidates (id) ON DELETE CASCADE,
    score        INTEGER NOT NULL CHECK (score BETWEEN 0 AND 100),
    interest_ids TEXT    NOT NULL DEFAULT '[]',
    scored_at    TEXT    NOT NULL,
    UNIQUE (channel_id, candidate_id)
);

CREATE INDEX ix_channel_items_candidate_id ON channel_items (candidate_id);

-- Bisherige Bewertungen: je Kanal der zugeordneten Themen eine Kanalmeldung mit derselben Punktzahl.
INSERT INTO channel_items (channel_id, candidate_id, score, interest_ids, scored_at)
SELECT i.channel_id, c.id, c.score, json_group_array(i.id), r.started_at
FROM candidates c
JOIN runs r ON r.id = c.run_id
JOIN json_each(c.interest_ids) j
JOIN interests i ON i.id = j.value
WHERE c.score IS NOT NULL AND c.status IN ('SCORED', 'SELECTED', 'DROPPED', 'COVERED')
GROUP BY i.channel_id, c.id;

UPDATE candidates SET scored_channel_ids = (SELECT json_group_array(id) FROM channels)
WHERE EXISTS (SELECT 1 FROM channel_items x WHERE x.candidate_id = candidates.id);

-- Bewertet, aber ohne passendes Thema: Der nächste Lauf ordnet sie ein, solange sie frisch sind.
UPDATE candidates SET status = 'NEW'
WHERE status = 'SCORED' AND NOT EXISTS (SELECT 1 FROM channel_items x WHERE x.candidate_id = candidates.id);

-- Bewertung einer Meldung im Überblick; title überlebt das Aufräumen der Fundstücke.
CREATE TABLE item_ratings (
    id            INTEGER PRIMARY KEY,
    candidate_id  INTEGER NOT NULL UNIQUE REFERENCES candidates (id) ON DELETE CASCADE,
    channel_id    INTEGER REFERENCES channels (id) ON DELETE SET NULL,
    title         TEXT    NOT NULL,
    value         TEXT    NOT NULL CHECK (value IN ('UP', 'DOWN')),
    applied_delta TEXT    NOT NULL DEFAULT '{}',
    reason        TEXT    CHECK (reason IS NULL OR length(reason) <= 300),
    rated_at      TEXT    NOT NULL
);

ALTER TABLE episode_topics ADD COLUMN channel_id INTEGER REFERENCES channels (id) ON DELETE SET NULL;
ALTER TABLE episode_topics ADD COLUMN channel_name TEXT;
ALTER TABLE episode_topics ADD COLUMN depth TEXT NOT NULL DEFAULT 'DEEP' CHECK (depth IN ('DEEP', 'BRIEF'));
ALTER TABLE episodes ADD COLUMN missing_channels TEXT NOT NULL DEFAULT '[]';
