-- Sperrliste (Issue #4): gesperrte Domains und Konten, global für alle Themenbereiche.
-- value ist normalisiert (SourceBlockNormalizer): Domain ohne www., kleingeschrieben, Punycode; Konten ohne @ bzw. r/.
CREATE TABLE source_blocks (
    id         INTEGER PRIMARY KEY,
    kind       TEXT    NOT NULL CHECK (kind IN ('DOMAIN', 'X_ACCOUNT', 'SUBREDDIT', 'GITHUB_OWNER')),
    value      TEXT    NOT NULL,
    created_at TEXT    NOT NULL,
    UNIQUE (kind, value)
);
