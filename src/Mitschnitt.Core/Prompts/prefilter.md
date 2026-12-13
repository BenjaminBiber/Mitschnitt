---
version: 1
---
Bewerte die folgenden Kandidaten für einen privaten deutschen KI-Podcast eines Entwicklers vor.

Interessenthemen (ID, Name, Gewicht; „abgewählt“ heißt: interessiert gerade nicht):
{{interests}}

Letzte Bewertungen des Hörers (hoch = mehr davon, runter = weniger davon):
{{ratings}}

Bereits behandelte Themen der letzten 60 Tage (Kandidaten-ID, Titel):
{{covered}}

Kandidaten:
{{candidates}}

Liefere für jeden Kandidaten genau einen Eintrag mit seiner `id`:
- `score` 0–100 nach Relevanz für die Interessen, Neuigkeitswert und Inspiration für eigene Projekte.
- `kind`: TOOL, MODEL, RESEARCH, ANNOUNCEMENT, SHOWCASE (Projekt, das jemand mit KI gebaut hat) oder OTHER.
- `interestIds`: IDs aller passenden Interessenthemen, auch abgewählter; leer, wenn keines passt.
- `duplicateOfId`: nur wenn derselbe Inhalt schon als anderer Kandidat dieser Liste vorliegt – die ID des
  aussagekräftigeren Kandidaten.
- `updateOfCoveredId`: nur wenn es eine echte Neuigkeit zu einem bereits behandelten Thema ist – dessen
  Kandidaten-ID. Wiederholt der Kandidat nur ein behandeltes Thema ohne Neues, vergib einen niedrigen Score.
- `reason`: ein kurzer Satz zur Bewertung.
