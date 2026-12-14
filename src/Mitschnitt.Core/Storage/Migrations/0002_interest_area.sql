-- Themenbereiche: jede Kachel und jedes eigene Thema kann zu einem Bereich gehören (Schlüssel aus TopicAreas, z. B. 'ki').
ALTER TABLE interests ADD COLUMN area TEXT;

-- Bis hierher gab es nur die KI-Kacheln.
UPDATE interests SET area = 'ki' WHERE predefined = 1;
