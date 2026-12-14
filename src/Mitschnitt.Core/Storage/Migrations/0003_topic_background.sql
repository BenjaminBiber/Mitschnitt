-- Hintergrund je Themenbeitrag (Issue #5): belegte Antworten auf Rückfragen aus allgemeinen Quellen,
-- JSON [{question, answer, sourceUrl}]. Ältere Beiträge haben keinen Hintergrund.
ALTER TABLE episode_topics ADD COLUMN background TEXT NOT NULL DEFAULT '[]';
