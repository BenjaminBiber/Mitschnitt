# Contract: Oberfläche, Tray, Benachrichtigungen, Kommandozeile

Sprache Deutsch. Die App heißt für Nutzer „Mitschnitt“; technische Namen (`NewsPlug.exe`, Datenordner, Repository)
bleiben `NewsPlug`. Gestaltung nach dem Mitschnitt-Entwurf: weißes Papier, schwarze Tinte, Orange als einzige
Akzentfarbe, Schrift Archivo (gebündelt), Linien statt Flächen, keine Rundungen und Schatten außer dem harten
Versatz beim Hover. Interaktionsregel: Hover hebt an und färbt orange, Klick drückt ein. Eigene Zeichen (Spule,
Pfeile, Laufwerkstasten) als SVG-Vorrat in `index.html`, sonst Material Icons (gebündelt). Breite ab 900 px sauber;
Tastaturbedienung für alle Aktionen; `prefers-reduced-motion` schaltet die Bewegungen ab.

## Tray

- Linksklick: Hauptfenster öffnen/in den Vordergrund.
- Kontextmenü: „Öffnen“ · „Folge jetzt erzeugen“ (deaktiviert bei aktivem Lauf) · „Letzte Folge
  abspielen“ · „Mitschnitt aktiv“ (Hauptschalter, Haken) · „Nach Updates suchen“ · „Beenden“
  (bei aktivem Lauf Rückfrage: „Lauf wird beim nächsten Start fortgesetzt“).
- Tooltip: „Mitschnitt – nächste Folge Di 06:00“ bzw. „Mitschnitt – Lauf: Analysiere 3/6“.
- Icon-Zustand: normal · Lauf aktiv · Fehler/Anmeldung nötig · abgeschaltet.

## Hauptfenster

Kopfleiste: Marke „Mitschnitt“ mit Spule, die Bereiche als Navigation, Knopf „Folge jetzt erzeugen“. Statuszeile am
unteren Rand: Status (nächster Termin / aktiver Schritt mit Fortschritt / Fehlerhinweis mit Link), Meldungen und
Version. Bereiche:

| Bereich | Inhalt |
|---|---|
| Übersicht | Kacheln: nächster Termin, letzter Lauf (Status), Monatsverbrauch (Claude, ElevenLabs %, X %), offene Tipps, letzte Folge mit Deck |
| Folgen | Archiv: je Folge eine Reihe mit Bandnummer, Titel, Datum, Dauer, Themenanzahl, Kennzeichen Flaute/Ersatzstimme und Kassette, zwei Reihen nebeneinander; Detail (`#/episodes/<id>`): Die Kassette fliegt ins Deck, die Liste rückt ins linke Drittel, rechts fahren Deck und Beitrag herein. Deck: Kassette als Abspielknopf (Spulen drehen spult), Tasten Zurückspulen/Abspielen/Vorspulen/Tempo/Auswerfen, Bandlineal, Zeit; beim Lesen klappt es zusammen. Beitrag: Datenzeile, Hook, Themen (Vorschaubild, Kennzeichen Showcase/Update/Tipp, Zusammenfassung, Belege, offene Fragen, Ressourcenlinks, Quellenlinks, Einsatzvorschlag, 👍/👎), Skript, Lauf-Hinweise, Inhalt der Folge, Ordner/Lauf/Löschen, neuere und ältere Folge. Esc oder Auswerfen führt zurück ins Archiv |
| Tipps | Eingabefeld + „Hinzufügen“; Liste offen/aufgenommen/abgelehnt (mit Grund und Folge-Link) |
| Quellen | Gruppiert nach Typ; hinzufügen, an/aus, löschen; letzter Abruf, letzter Fehler, Abrufweg |
| Themen | Kacheln an/aus, Gewicht (Anzeige), eigene Themen anlegen/bearbeiten/löschen |
| Projekte | Ordner wählen, Steckbrief (Zweck, Technik, Struktur, Baustellen), Status, „Jetzt aktualisieren“, Notizen |
| Verbrauch | Monat wählbar; Claude je Lauf/Schritt (Tokens, Websuchen, gemeldete Kosten, Dauer); ElevenLabs und X gegen Limit |
| Einstellungen | Reiter: Allgemein (Hauptschalter, Autostart, Ausgabeordner) · Zeitplan · Folge (Längen, Themen, Showcases, Aktualität, Sprechweise) · Claude (Profil, Pfad, Prüfen, Modelle je Schritt) · Stimmen (Dienst, Stimmen, Probe, Aussprache) · Zugänge (ElevenLabs, X, Reddit, GitHub: hinterlegt ja/nein) · Limits · Über/Updates |

Ersteinrichtung (beim ersten Start, vor jedem Lauf): 1. Claude-Konto wählen + Prüfen · 2. Themen
(mind. 3) + eigene · 3. Quellen prüfen · 4. Projekte (optional) · 5. Stimmen/ElevenLabs (optional,
sonst Windows-Stimme) · 6. Ausgabeordner · Fertig.

Leer-, Lade- und Fehlerzustände je Bereich mit kurzem Text und Aktion (z. B. „Noch keine Folge – jetzt
erzeugen“).

## Benachrichtigungen

| Anlass | Text (Beispiel) | Klick |
|---|---|---|
| Folge fertig | „Neue Folge: <Titel> (6:12)“ | Folge öffnen |
| Flaute | „Diesmal nichts Berichtenswertes“ | Folge (Hinweis) |
| Teilweise | „Folge fertig – 1 Quelle ausgefallen, Ersatzstimme genutzt“ | Folge |
| Fehler | „Lauf abgebrochen: <Schritt> – <Ursache>“ (Schritt als Hauptwort, z. B. „Analyse“) | Lauf |
| Pausiert | „Claude-Limit erreicht – Lauf pausiert und setzt automatisch fort“ bzw. „Kein Netz – Lauf pausiert und setzt nach der Verbindung automatisch fort“; einmal je Pause, nicht bei jedem neuen Versuch | Lauf |
| Anmeldung | „Claude-Konto <Profil> ist nicht angemeldet“ | Einstellungen › Claude |
| Blockiert (sonst) | „Lauf nicht möglich: <Ursache>“ (z. B. Claude fehlt, Hauptschalter aus) | Lauf |
| Limit 80 % | „ElevenLabs: 82 % des Monatslimits verbraucht“ bzw. „X (API): …“; einmal je Monat und Dienst | Verbrauch |

„Lauf erneut anstoßen“ (`run.retry`): Knopf in der Laufansicht und in den Übersicht-Kacheln bei pausiertem, abgebrochenem
oder blockiertem Lauf.

## Kommandozeile

`NewsPlug.exe` (startet bzw. zeigt laufende Instanz) · `--background` (Autostart, ohne Fenster) ·
`--run-now` (startet Lauf in laufender Instanz) · Velopack-Hooks (`--veloapp-*`).
