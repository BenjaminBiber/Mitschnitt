# Contract: Oberfläche, Tray, Benachrichtigungen, Kommandozeile

Sprache Deutsch. Die App heißt „Mitschnitt“, ebenso Programmdatei, Datenordner und Repository.
Gestaltung nach dem Mitschnitt-Entwurf: weißes Papier, schwarze Tinte, Orange als einzige
Akzentfarbe, Schrift Archivo (gebündelt), Linien statt Flächen, keine Rundungen und Schatten außer dem harten
Versatz beim Hover. Interaktionsregel: Hover hebt an und färbt orange, Klick drückt ein. Eigene Zeichen (Spule,
Pfeile, Laufwerkstasten, einfarbige Anbieter-Zeichen der Quellen) als SVG-Vorrat in `index.html`, sonst Material Icons (gebündelt). Breite ab 900 px sauber;
Tastaturbedienung für alle Aktionen; `prefers-reduced-motion` schaltet die Bewegungen ab.

## Tray

- Linksklick: Hauptfenster öffnen/in den Vordergrund.
- Kontextmenü: „Öffnen“ · „Folge jetzt erzeugen“ (deaktiviert bei aktivem Lauf) · „Letzte Folge
  abspielen“ (öffnet die Folge unter „Folgen“ im Deck und spielt sie) · „Mitschnitt aktiv“ (Hauptschalter, Haken) · „Nach Updates suchen“ · „Beenden“
  (bei aktivem Lauf Rückfrage: „Lauf wird beim nächsten Start fortgesetzt“).
- Tooltip: „Mitschnitt – nächste Folge Di 06:00“ bzw. „Mitschnitt – Lauf: Analysiere 3/6“.
- Icon-Zustand: normal · Lauf aktiv · Fehler/Anmeldung nötig · abgeschaltet. Logo ist eine orange Bandspule mit
  weißer Nabe auf transparentem Grund (keine Kachel, auch im macOS-Symbol), deren Band unten nach rechts abläuft;
  Lauf aktiv: Spule ohne Band mit Marke rechts unten (oranger Aufnahmepunkt auf Tinte, weißer Rand); Fehler: dieselbe
  Marke mit orangem „!“; abgeschaltet: grau. Vorlagen und ICO-Dateien in `src/Mitschnitt.App/Assets/`,
  erzeugt mit `node tools/icons/build-icons.mjs`.

## Hauptfenster

Kopfleiste: Marke „Mitschnitt“ mit Spule, die Bereiche als Navigation, Knopf „Folge jetzt erzeugen“. Statuszeile am
unteren Rand: Status (nächster Termin / aktiver Schritt mit Fortschritt / Fehlerhinweis mit Link), Meldungen und
Version. Bereiche:

| Bereich | Inhalt |
|---|---|
| Übersicht | Flache Kennzahlen-Leiste: nächster Termin bzw. aktiver Lauf, letzter Lauf (Status), Monatsverbrauch (Claude, ElevenLabs %, X %), offene Tipps; jede Kennzahl führt als Ganzes in ihren Bereich. Darunter die letzte Folge mit Bandnummer, Titel, Hook und ihrer Kassette; ein Klick auf die Kassette öffnet die Folge unter „Folgen“, gespielt wird dort |
| Folgen | Archiv: je Folge eine Reihe mit Bandnummer, Titel, Datum, Dauer, Themenanzahl, Kennzeichen Flaute/Ersatzstimme und Kassette, zwei Reihen nebeneinander; Detail (`#/episodes/<id>`): Die Kassette fliegt ins Deck, die Liste rückt ins linke Drittel, rechts fahren Deck und Beitrag herein. Deck: Kassette als Abspielknopf (Spulen drehen spult), Tasten Zurückspulen/Abspielen/Vorspulen/Tempo/Auswerfen, Bandlineal, Zeit; beim Lesen klappt es zusammen. Beitrag: Datenzeile, Hook, Themen (Vorschaubild, Kennzeichen Showcase/Update/Tipp, Zusammenfassung, Belege, offene Fragen, Ressourcenlinks, Quellenlinks, Einsatzvorschlag, 👍/👎), Skript, Lauf-Hinweise, Inhalt der Folge, Ordner/Lauf/Löschen, neuere und ältere Folge. Esc oder Auswerfen führt zurück ins Archiv |
| Tipps | Knopf „Tipp einreichen“ öffnet den Dialog (Adresse, Notiz); eingereichte Tipps als Kacheln: offen (löschbar), übernommen (mit Folge-Link), abgelehnt (mit Grund); Zählung je Zustand im Kopf |
| Quellen | Liste, gruppiert nach Typ; an/aus, löschen; letzter Abruf, letzter Fehler, Abrufweg; „Quelle hinzufügen“ öffnet den Dialog (Typ, Wert mit Prüfung je Typ, Anzeigename) |
| Themen | Je Themenbereich (KI, Tech, Landwirtschaft) ein Abschnitt: Kacheln an/aus, Gewicht (Anzeige), Knopf „Quellen-Paket hinzufügen“; eigene Themen als Liste mit Schalter und Bereich, löschen; anlegen und bearbeiten im Dialog mit Bereichswahl. Im Reiter Stimmen wählt man Sprecher A und B aus den Stimmen des ElevenLabs-Kontos oder trägt eine Voice-ID ein |
| Projekte | Eine Karte je Projekt: Status, Name, Pfad, Zweck als Leitsatz, Technik/Struktur/Baustellen als Zeilen, Notizen als Text; die drei Aktionen „Notizen“ (Dialog), „Aktualisieren“, „Entfernen“ stehen als Fußleiste immer am unteren Kartenrand. „Projekt hinzufügen“ öffnet den Dialog (Ordner eintippen oder über den nativen Ordnerdialog wählen, Notizen) |
| Verbrauch | Monat wählbar; ElevenLabs und X als Füllstand gegen das Limit mit Warnmarke; Claude: Kennzahlen (Kosten, Aufrufe, Tokens, Websuchen, Dauer), Säulen „Kosten je Lauf“ (abgebrochene Läufe schraffiert, Flauten umrandet) und Balken „Kosten je Schritt“ (größter Posten orange); Läufe zum Aufklappen mit der Tabelle je Schritt (Tokens, Websuchen, gemeldete Kosten, Dauer) |
| Einstellungen | Reiter mit gleitender Tintenmarke, der Inhalt fährt aus der Richtung des Wechsels ein: Allgemein (Hauptschalter, Autostart, Ausgabeordner) · Zeitplan · Folge (Längen, Themen, Showcases, Aktualität, Sprechweise) · Claude (Profil, Pfad, Prüfen, Modelle je Schritt) · Stimmen (Dienst, Stimmen, Probe, Aussprache) · Zugänge (ElevenLabs, X, Reddit, GitHub: hinterlegt ja/nein) · Limits · Über/Updates |

Dialoge: Hinzufügen und Bearbeiten (Tipp, Quelle, eigenes Thema, Projekt, Projekt-Notizen) laufen über einen modalen
Dialog. Er hebt sich beim Erscheinen aus der Seite (der harte Versatz wächst) und drückt sich beim Schließen wieder
hinein. Eine Ablehnung – der Vorprüfung oder der App – steht im Dialog, er rüttelt kurz, die Eingaben bleiben. Esc, das
Kreuz, „Abbrechen“ und ein Klick neben den Dialog schließen ihn; ein Wechsel des Bereichs auch.

Ersteinrichtung (beim ersten Start, vor jedem Lauf): 1. Claude-Konto wählen + Prüfen · 2. Themen
(mind. 3) + eigene · 3. Quellen prüfen · 4. Projekte (optional) · 5. Stimmen/ElevenLabs (optional,
sonst Windows-Stimme; auf dem Mac „Ohne Stimme“, die Folge entsteht dann als Skript ohne Audio) · 6. Ausgabeordner · Fertig.
Beschriftungen, die vom System abhängen („Mit Windows starten“ bzw. „Bei der Anmeldung starten“, Ersatzstimme), kommen aus
`js/platform.js` nach `app.version` › `platform`. Links stehen die Schritte als nummerierte Leiste (erledigte mit Haken,
sie führen zurück); beim Wechsel läuft das orange Feld beim alten Schritt nach links aus und wächst beim neuen von links,
wie der Lesefortschritt in „Inhalt der Folge“. Rechts steht der Schritt über die volle Breite mit großer Nummer; Konto und
Sprachdienst sind Auswahlkacheln. Die Zeichen kommen aus dem eigenen SVG-Vorrat.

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

Windows (Avalonia-Hülle): Benachrichtigungen als Windows-Toast mit Absender „Mitschnitt“; ein Klick zeigt das Fenster
und springt zur Route (solange die App läuft). Fehler bleiben stehen, bis sie weggeklickt werden.

macOS (Avalonia-Hülle): Benachrichtigungen über `osascript` (`display notification`, Titel „Mitschnitt“, Anlass als
Untertitel) ohne Klickziel; ein Klick öffnet nur die Mitteilungszentrale. Ohne Fenster verschwindet das Dock-Symbol,
das Symbol in der Menüleiste bleibt; ein Klick darauf öffnet immer das Menü. Es ist eine schwarze Vorlage
(`menubar-<zustand>.png`, 22 pt), die macOS der hellen oder dunklen Leiste anpasst: Spule (normal), mit Punkt
(Lauf), mit Ausrufezeichen (Fehler), Umriss (abgeschaltet).

„Lauf erneut anstoßen“ (`run.retry`): Knopf in der Laufansicht und in den Übersicht-Kacheln bei pausiertem, abgebrochenem
oder blockiertem Lauf.

## Kommandozeile

`Mitschnitt.exe` (startet bzw. zeigt laufende Instanz) · `--background` (Autostart, ohne Fenster) ·
`--run-now` (startet Lauf in laufender Instanz) · Velopack-Hooks (`--veloapp-*`).
