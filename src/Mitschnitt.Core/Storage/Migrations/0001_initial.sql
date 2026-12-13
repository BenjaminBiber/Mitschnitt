-- Erste Migration: alle Tabellen aus specs/001-desktop-app/data-model.md.
-- Zeitstempel als UTC-ISO-8601-Text, Wahrheitswerte als INTEGER 0/1.

CREATE TABLE sources (
    id                 INTEGER PRIMARY KEY,
    type               TEXT    NOT NULL CHECK (type IN ('HN_STORIES', 'HN_SHOW', 'GITHUB_SEARCH', 'YOUTUBE_CHANNEL', 'FEED', 'PAGE_WATCH', 'REDDIT', 'X_ACCOUNT', 'X_SEARCH')),
    value              TEXT    NOT NULL,
    label              TEXT,
    is_showcase_source INTEGER NOT NULL DEFAULT 0,
    enabled            INTEGER NOT NULL DEFAULT 1,
    cursor             TEXT,
    last_fetched_at    TEXT,
    last_error         TEXT,
    UNIQUE (type, value)
);

CREATE TABLE runs (
    id                 INTEGER PRIMARY KEY,
    trigger            TEXT    NOT NULL CHECK (trigger IN ('SCHEDULED', 'CATCH_UP', 'MANUAL')),
    scheduled_for      TEXT,
    collect_since      TEXT    NOT NULL,
    status             TEXT    NOT NULL CHECK (status IN ('RUNNING', 'PAUSED', 'SUCCEEDED', 'PARTIAL', 'NOTHING', 'FAILED', 'BLOCKED')),
    started_at         TEXT    NOT NULL,
    finished_at        TEXT,
    claude_cli_version TEXT,
    claude_profile     TEXT,
    notes              TEXT    NOT NULL DEFAULT '[]'
);

-- Höchstens ein aktiver Lauf (RUNNING oder PAUSED).
CREATE UNIQUE INDEX ux_runs_single_active ON runs ((1)) WHERE status IN ('RUNNING', 'PAUSED');

CREATE TABLE candidates (
    id                     INTEGER PRIMARY KEY,
    topic_key              TEXT    NOT NULL UNIQUE,
    run_id                 INTEGER NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
    kind                   TEXT    NOT NULL CHECK (kind IN ('TOOL', 'MODEL', 'RESEARCH', 'ANNOUNCEMENT', 'SHOWCASE', 'OTHER')),
    origin                 TEXT    NOT NULL CHECK (origin IN ('AUTO', 'TIP')),
    score                  INTEGER CHECK (score BETWEEN 0 AND 100),
    interest_ids           TEXT    NOT NULL DEFAULT '[]',
    update_of_candidate_id INTEGER REFERENCES candidates (id) ON DELETE SET NULL,
    status                 TEXT    NOT NULL CHECK (status IN ('NEW', 'SCORED', 'REJECTED', 'SELECTED', 'DROPPED', 'COVERED')),
    reject_reason          TEXT
);

CREATE INDEX ix_candidates_run_id ON candidates (run_id);
CREATE INDEX ix_candidates_status ON candidates (status);

CREATE TABLE findings (
    id            INTEGER PRIMARY KEY,
    source_id     INTEGER REFERENCES sources (id) ON DELETE SET NULL,
    external_id   TEXT    NOT NULL,
    url           TEXT    NOT NULL,
    title         TEXT    NOT NULL,
    text          TEXT    NOT NULL CHECK (length(text) <= 4000),
    author        TEXT,
    published_at  TEXT,
    engagement    INTEGER,
    fetch_path    TEXT    NOT NULL CHECK (fetch_path IN ('DIRECT', 'WEB_SEARCH', 'X_API', 'REDDIT_API', 'TIP')),
    image_url     TEXT,
    candidate_id  INTEGER REFERENCES candidates (id) ON DELETE SET NULL,
    first_seen_at TEXT    NOT NULL
);

-- external_id ist je Quelle eindeutig; Tipps (source_id NULL) zählen als eine gemeinsame Quelle.
CREATE UNIQUE INDEX ux_findings_source_external ON findings (ifnull(source_id, 0), external_id);
CREATE INDEX ix_findings_candidate_id ON findings (candidate_id);
CREATE INDEX ix_findings_first_seen_at ON findings (first_seen_at);

CREATE TABLE episodes (
    id               INTEGER PRIMARY KEY,
    run_id           INTEGER NOT NULL UNIQUE REFERENCES runs (id),
    kind             TEXT    NOT NULL CHECK (kind IN ('FULL', 'SHORT', 'NOTHING')),
    title            TEXT    NOT NULL,
    hook             TEXT    NOT NULL,
    script           TEXT    NOT NULL,
    audio_file       TEXT,
    audio_voice      TEXT    CHECK (audio_voice IN ('ELEVENLABS', 'WINDOWS')),
    duration_seconds INTEGER,
    export_path      TEXT,
    export_status    TEXT    CHECK (export_status IN ('EXPORTED', 'FAILED')),
    notes            TEXT,
    created_at       TEXT    NOT NULL
);

CREATE TABLE tips (
    id         INTEGER PRIMARY KEY,
    url        TEXT    NOT NULL CHECK (url LIKE 'http://%' OR url LIKE 'https://%'),
    note       TEXT,
    status     TEXT    NOT NULL DEFAULT 'OPEN' CHECK (status IN ('OPEN', 'TAKEN', 'REJECTED')),
    episode_id INTEGER REFERENCES episodes (id) ON DELETE SET NULL,
    reason     TEXT,
    created_at TEXT    NOT NULL
);

CREATE INDEX ix_tips_status ON tips (status);

CREATE TABLE interests (
    id          INTEGER PRIMARY KEY,
    name        TEXT    NOT NULL UNIQUE,
    description TEXT,
    predefined  INTEGER NOT NULL DEFAULT 0,
    selected    INTEGER NOT NULL DEFAULT 0,
    weight      REAL    NOT NULL DEFAULT 1.0 CHECK (weight BETWEEN 0.2 AND 2.0)
);

CREATE TABLE projects (
    id               INTEGER PRIMARY KEY,
    name             TEXT    NOT NULL,
    path             TEXT    NOT NULL UNIQUE,
    enabled          INTEGER NOT NULL DEFAULT 1,
    brief            TEXT    CHECK (length(brief) <= 6000),
    notes            TEXT,
    brief_status     TEXT    NOT NULL DEFAULT 'PENDING' CHECK (brief_status IN ('PENDING', 'READY', 'STALE', 'FAILED')),
    brief_updated_at TEXT,
    snapshot_hash    TEXT
);

CREATE TABLE episode_topics (
    id                   INTEGER PRIMARY KEY,
    episode_id           INTEGER NOT NULL REFERENCES episodes (id) ON DELETE CASCADE,
    candidate_id         INTEGER REFERENCES candidates (id) ON DELETE SET NULL,
    position             INTEGER NOT NULL,
    is_main              INTEGER NOT NULL DEFAULT 0,
    is_showcase          INTEGER NOT NULL DEFAULT 0,
    is_update            INTEGER NOT NULL DEFAULT 0,
    update_of_episode_id INTEGER REFERENCES episodes (id) ON DELETE SET NULL,
    is_tip               INTEGER NOT NULL DEFAULT 0,
    title                TEXT    NOT NULL,
    summary              TEXT    NOT NULL,
    facts                TEXT    NOT NULL,
    open_questions       TEXT    NOT NULL DEFAULT '[]',
    links                TEXT    NOT NULL DEFAULT '[]',
    source_urls          TEXT    NOT NULL DEFAULT '[]',
    image_url            TEXT,
    suggestion           TEXT,
    UNIQUE (episode_id, position)
);

CREATE INDEX ix_episode_topics_candidate_id ON episode_topics (candidate_id);

CREATE TABLE ratings (
    id               INTEGER PRIMARY KEY,
    episode_topic_id INTEGER NOT NULL UNIQUE REFERENCES episode_topics (id) ON DELETE CASCADE,
    value            TEXT    NOT NULL CHECK (value IN ('UP', 'DOWN')),
    applied_delta    TEXT    NOT NULL DEFAULT '{}',
    rated_at         TEXT    NOT NULL
);

CREATE TABLE run_steps (
    id          INTEGER PRIMARY KEY,
    run_id      INTEGER NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
    step        TEXT    NOT NULL,
    item_key    TEXT    NOT NULL DEFAULT '',
    status      TEXT    NOT NULL CHECK (status IN ('PENDING', 'RUNNING', 'PAUSED', 'DONE', 'SKIPPED', 'FAILED')),
    output      TEXT,
    error       TEXT,
    attempts    INTEGER NOT NULL DEFAULT 0,
    started_at  TEXT,
    finished_at TEXT,
    UNIQUE (run_id, step, item_key)
);

CREATE TABLE claude_calls (
    id                    INTEGER PRIMARY KEY,
    run_id                INTEGER REFERENCES runs (id) ON DELETE SET NULL,
    step                  TEXT    NOT NULL,
    item_key              TEXT    NOT NULL DEFAULT '',
    model                 TEXT    NOT NULL,
    input_tokens          INTEGER NOT NULL DEFAULT 0,
    output_tokens         INTEGER NOT NULL DEFAULT 0,
    cache_read_tokens     INTEGER NOT NULL DEFAULT 0,
    cache_creation_tokens INTEGER NOT NULL DEFAULT 0,
    web_searches          INTEGER NOT NULL DEFAULT 0,
    web_fetches           INTEGER NOT NULL DEFAULT 0,
    reported_cost_usd     REAL,
    duration_ms           INTEGER NOT NULL DEFAULT 0,
    num_turns             INTEGER NOT NULL DEFAULT 0,
    outcome               TEXT    NOT NULL CHECK (outcome IN ('OK', 'SCHEMA_ERROR', 'AUTH', 'USAGE_LIMIT', 'TIMEOUT', 'ERROR')),
    at                    TEXT    NOT NULL
);

CREATE INDEX ix_claude_calls_run_id ON claude_calls (run_id);
CREATE INDEX ix_claude_calls_at ON claude_calls (at);

CREATE TABLE usage_ledger (
    id      INTEGER PRIMARY KEY,
    service TEXT    NOT NULL CHECK (service IN ('ELEVENLABS', 'X_API')),
    month   TEXT    NOT NULL,
    amount  REAL    NOT NULL,
    kind    TEXT    NOT NULL CHECK (kind IN ('RESERVED', 'BOOKED', 'RELEASED')),
    run_id  INTEGER REFERENCES runs (id) ON DELETE SET NULL,
    detail  TEXT,
    at      TEXT    NOT NULL
);

CREATE INDEX ix_usage_ledger_service_month ON usage_ledger (service, month);

CREATE TABLE pronunciations (
    id      INTEGER PRIMARY KEY,
    term    TEXT    NOT NULL UNIQUE COLLATE BINARY,
    spoken  TEXT    NOT NULL,
    enabled INTEGER NOT NULL DEFAULT 1
);
