---
version: 1
---
Suche mit höchstens 8 Websuchen aktuelle Meldungen für einen Themenkanal. Was ihn ausmacht, beschreibt der Hörer selbst mit
Blickwinkel und Stichworten:

{{channel}}

Berücksichtige nur Meldungen, die am {{since}} (UTC) oder später veröffentlicht wurden.
Verweise immer auf die Originalquelle: Hersteller, Behörde, Projekt, Verband oder das Medium, das zuerst berichtet hat. Nimm keine
Suchergebnisseiten, Sammelseiten, Foren und Werbung. Nenne jede Meldung nur einmal und höchstens drei vom selben Anbieter.
Liefere je Meldung `url`, `title`, `text` (was die Quelle selbst sagt, höchstens 1.000 Zeichen) und `publishedAt` als
ISO-8601-Zeitpunkt; ohne belegtes Datum lass die Meldung weg. Ergänze `author`, falls bekannt. Höchstens 20 Meldungen, die
wichtigsten zuerst; erfinde keine Meldungen, Daten oder URLs. Findest du nichts Passendes, gib eine leere Liste zurück.
