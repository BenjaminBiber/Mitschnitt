---
version: 3
---
Bewerte die folgenden Kandidaten für einen privaten deutschen Nachrichten-Podcast vor. Worum es in dem Podcast geht,
bestimmt allein das Hörerprofil; Kandidaten außerhalb seiner Bereiche und Themen bekommen einen niedrigen Score.

Hörerprofil:
{{profile}}

Interessenthemen (ID, Name, Gewicht; „abgewählt“ heißt: interessiert gerade nicht):
{{interests}}

Letzte Bewertungen des Hörers (hoch = mehr davon, runter = weniger davon). Steht bei runter ein Grund, gilt er
statt des Titels: Werte Kandidaten ab, auf die genau dieser Grund zutrifft, nicht das ganze Thema.
{{ratings}}

Bereits behandelte Themen der letzten 60 Tage (Kandidaten-ID, Titel):
{{covered}}

Kandidaten:
{{candidates}}

Liefere für jeden Kandidaten genau einen Eintrag mit seiner `id`:
- `score` 0–100 nach Relevanz für die Interessen, Neuigkeitswert und Nutzen für die eigene Praxis des Hörers.
- `kind`: TOOL (Werkzeug, Produkt, Maschine), MODEL (neues KI-Modell), RESEARCH (Studie, Forschung), ANNOUNCEMENT
  (Ankündigung, Beschluss, Marktmeldung), SHOWCASE (etwas, das jemand selbst gebaut oder umgesetzt hat und vorzeigt) oder OTHER.
- `interestIds`: IDs aller passenden Interessenthemen, auch abgewählter; leer, wenn keines passt.
- `duplicateOfId`: nur wenn derselbe Inhalt schon als anderer Kandidat dieser Liste vorliegt – die ID des
  aussagekräftigeren Kandidaten.
- `updateOfCoveredId`: nur wenn es eine echte Neuigkeit zu einem bereits behandelten Thema ist – dessen
  Kandidaten-ID. Wiederholt der Kandidat nur ein behandeltes Thema ohne Neues, vergib einen niedrigen Score.
- `reason`: ein kurzer Satz zur Bewertung.
