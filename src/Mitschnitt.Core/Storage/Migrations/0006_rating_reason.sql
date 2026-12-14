-- Grund zu einem Daumen runter, vom Hörer frei formuliert (z. B. „Maschine zu groß für meinen Betrieb“).
-- Geht in das Vorsortieren ein; ältere Bewertungen haben keinen Grund.
ALTER TABLE ratings ADD COLUMN reason TEXT CHECK (reason IS NULL OR length(reason) <= 300);
