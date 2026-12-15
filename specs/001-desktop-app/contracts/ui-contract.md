# Contract: Oberfläche, Tray, Benachrichtigungen, Kommandozeile

Sprache Deutsch. Die App heißt „Mitschnitt“, ebenso Programmdatei, Datenordner und Repository.
Gestaltung nach dem Mitschnitt-Entwurf: weißes Papier, schwarze Tinte, Orange als einzige
Akzentfarbe, Schrift Archivo (gebündelt), Linien statt Flächen, keine Rundungen und Schatten außer dem harten
Versatz beim Hover. Interaktionsregel: Hover hebt an und färbt orange, Klick drückt ein. Eigene Zeichen (Spule,
Pfeile, Laufwerkstasten, einfarbige Anbieter-Zeichen der Quellen) als SVG-Vorrat in `index.html`, sonst Material Icons (gebündelt). Breite ab 900 px sauber;
Tastaturbedienung für alle Aktionen; `prefers-reduced-motion` schaltet die Bewegungen ab.

Bewegung (`css/base.css`, `css/controls.css`, `js/motion.js`): Jede Elementart bewegt sich überall gleich, mit
gemeinsamen Dauern (`--t-press` 70 ms, `--t-fast` 140, `--t-base` 260, `--t-move` 520, `--t-enter` 420) und Kurven
(`--ease`, `--pop`, `--antic` und `--antic-pop` mit Ausholen). Bei einer Eingabe holt das Element erst aus und springt
dann; diese Keyframes laufen nur nach einer Eingabe (`data-touched`), nicht beim ersten Zeichnen.
- Knöpfe: Beim Hover hebt sich der Knopf, und die orange Wand (der 3D-Rand) zeichnet sich nacheinander ein, erst die
  Unterkante von links, dann die rechte Kante von unten. Beim Klick fährt der Knopf in die Wand hinein, bis sie verschwindet.
- Kontrollkästchen, Optionsfelder, Schalter, Wochentage und Auswahlkacheln: Die Tinte füllt mit Ausholen, Haken und Punkt
  zeichnen sich ein und sitzen mittig.
- Segmente und Reiter: Eine weiße Marke mit `difference`-Mischung gleitet zum gewählten Eintrag und kehrt die Schrift
  darunter um.
- Zahlenfelder: Plus und Minus rollen die Zahl in ihre Richtung; am Rand rüttelt das Feld.
- Regler: Ein Klick auf die Bahn lässt den Griff erst zurückziehen, dann über das Ziel hinaus springen und einrasten; die
  Zahl zählt mit.
- Auswahllisten ersetzen das native `select` (Wert und `change` bleiben). Die Liste klappt in der obersten Ebene
  (Popover) am Knopf auf, über Dialogen und ohne Abschneiden.
- Textfelder: Beim Fokus erscheinen ein oranger Schatten und ein Balken unten; eine Ablehnung rüttelt das Feld.
- Der Fokusrahmen blendet bei Tastaturbedienung ein.

Überschriften stehen ohne Dachzeile darüber.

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
| Übersicht | Flache Kennzahlen-Leiste: nächster Termin bzw. aktiver Lauf, letzter Lauf (Status), Monatsverbrauch (Claude, ElevenLabs %, X %), offene Tipps; jede Kennzahl führt als Ganzes in ihren Bereich. Darunter der Abschnitt „Letzte Folge“ mit Kopfzeile („Alle Folgen“ führt ins Archiv): links Bandnummer, Titel, Hook, Eckdaten (Erschienen, Länge, Inhalt) und der Knopf „Folge öffnen“, rechts ihre Kassette als 3D-Körper, der sich dem Mauszeiger zuneigt (ohne WebGL 2 das Standbild, bei reduzierter Bewegung ruhig); Knopf, Titel und Kassette öffnen die Folge unter „Folgen“, die Kassette fliegt dabei von ihrem Platz auf der Übersicht ins Deck, gespielt wird dort |
| Überblick | Je aktivem Themenkanal ein Abschnitt mit den stärksten Meldungen seines Zeitraums: Satz, Quellenlinks, Zahl unabhängiger Quellen, Alter, Kennzeichen (Update, in Folge n), 👍/👎 mit freiwilligem Grund, „Als Tipp“; Kopfzeile mit letzter Aktualisierung, wartenden Meldungen und „Überblick jetzt aktualisieren“; ab 8 Kanälen eine Sprungliste, ab 20 sind die Kanäle eingeklappt |
| Folgen | Archiv: je Folge eine Reihe mit Bandnummer, Titel, Datum, Dauer, Themenanzahl, Kennzeichen Flaute/Ersatzstimme und Kassette, zwei Reihen nebeneinander; Detail (`#/episodes/<id>`): Die Kassette fliegt ins Deck, die Liste rückt ins linke Drittel, rechts fahren Deck und Beitrag herein. Deck: Kassette als Abspielknopf (Spulen drehen spult), Tasten Zurückspulen/Abspielen/Vorspulen/Tempo/Auswerfen, Bandlineal, Zeit; beim Lesen klappt es zusammen. Beitrag: Datenzeile, Hook, Themen (Vorschaubild grau, ein Klick öffnet es im Vollbild und in Farbe: es wächst aus der Vorschau heraus, Esc, Klick oder Kreuz schließen; Kanalname und Kennzeichen Vertieft/Kurzmeldung/Showcase/Update/Tipp, Zusammenfassung, Einsatzidee als Kachel mit Projekt, Idee, „Wo“ und „Was es bringt“, Ressourcenlinks, Belege, Hintergrund (Frage, Antwort, Link; getrennt von den Belegen der Neuigkeit) und offene Fragen eingeklappt mit Anzahl, Quellenlinks, 👍/👎, „Quelle sperren“: Dialog mit den Konten und Domains aus Fundstellen, Belegen, Hintergrund und Links des Themas, auch wenn sie nicht unter Quellen eingetragen sind, ein Klick sperrt; nach 👎 ein freiwilliges Feld „Was hat nicht gepasst?“), Skript, Lauf-Hinweise, Kanäle ohne Platz in der Folge, Inhalt der Folge nach Kanälen, Ordner/Lauf/Löschen, „An Telegram senden“ (an den verbundenen Chat; ohne Verbindung mit Hinweis auf Einstellungen › Telegram), neuere und ältere Folge. Esc oder Auswerfen führt zurück ins Archiv |
| Tipps | Knopf „Tipp einreichen“ öffnet den Dialog (Adresse, Notiz); eingereichte Tipps als Kacheln: offen (löschbar), übernommen (mit Folge-Link), abgelehnt (mit Grund); Zählung je Zustand im Kopf |
| Quellen | Zuerst „Abdeckung“: je Themenkanal eine aufklappbare Zeile mit Summe, Kennzeichen („Unversorgt“, „Pausiert“, auffällige Quellen) und darin je Quelle Geliefert, Über der Schwelle, Letzter Erfolg und Zustand (Fehler, Still, Viel Rauschen, Aus, Gesperrt), dazu „Quellen zuordnen“ und „Vorschläge ansehen“. Darunter je Typ ein Abschnitt unter einem Trennstrich mit Anbieter-Zeichen, Name und Zählung; die Abschnitte stehen untereinander; darin die Quellen als kompakte, gleich hohe Kacheln: oben Schalter an/aus, Name und Löschen; unter dem Namen der letzte Fehler, sonst der Wert hinter dem Anzeigenamen; darunter eine Zeile mit letztem Abruf (kurz: „heute 06:02“), Abrufweg und Showcase, zuletzt die Themenkanäle der Quelle („Für alle Kanäle“ oder Namen), ein Klick darauf öffnet die Zuordnung; jede Zeile einzeilig, der volle Text im Tooltip; ausgeschaltete Kacheln gestrichelt, fehlerhafte mit orangem Rand links, gesperrte mit orangem Rand links, durchgestrichenem Namen und Kennzeichen „gesperrt“; „Sperren“ (Material Icon `block`) an Reddit-, X-Account-, Feed- und Seiten-Kacheln (nicht an privaten Feeds) sperrt Konto bzw. Domain nach Rückfrage; „Quelle hinzufügen“ öffnet den Dialog (Typ, Wert mit Prüfung je Typ, Anzeigename); ist die Quelle gesperrt, fragt er „Sperre aufheben und Quelle anlegen?“; „Vorschläge für meine Themen“ öffnet den Dialog mit den Quellen aus dem Themenkatalog zu den gewählten Themen, je Kachel gruppiert, allgemeine zuletzt, mit Kästchen (vorgewählt: alle fehlenden außer kostenpflichtigen), Kennzeichen für Zugang, „ungeprüft“ und „schon da“ (nicht anwählbar), gesperrte fehlen; „Auswahl übernehmen“ trägt die angehakten ein; „Von Claude vorschlagen lassen“ öffnet einen zweistufigen Dialog (Thema oder Selbstbeschreibung → „Vorschläge suchen“, Hinweis, dass es Minuten dauern kann und zum Abo-Verbrauch zählt → Liste wie im Dialog „Vorschläge“ mit Prüfstatus je Eintrag, nicht erreichbare nicht vorgewählt → „Auswahl übernehmen“); „Privater Feed“ öffnet den Dialog für bezahlte Newsletter (persönliche Feed-Adresse, Anzeigename, Hinweis auf Substack/Ghost/Steady und auf die verschlüsselte Ablage; „Prüfen und hinzufügen“ ruft den Feed einmal ab). Kacheln privater Feeds zeigen ein Schloss und „Privater Feed · Host“, nie die Adresse, und haben „Adresse ersetzen“ (Schlüssel-Zeichen). Darunter der Abschnitt „Gesperrt“ (spec.md › FR-059): je Sperre eine Zeile mit Art, Wert (`beispiel.de`, `@konto`, `r/sub`, `github.com/org`) und „Aufheben“; „Sperre hinzufügen“ öffnet den Dialog (Art, Wert oder Adresse mit Prüfung je Art) |
| Themen | Je Themenkanal ein Abschnitt; Kanäle legt man im Dialog neu oder aus einer Vorlage (KI, Tech, Landwirtschaft) an, bearbeitet (Name, Blickwinkel, Schwelle, Aktualität, Grenzen, Suchauftrag), pausiert oder löscht sie und ordnet ihnen Quellen zu. Im Abschnitt: Wichtigkeit als Segment „Weniger · Normal · Wichtig“ (Tooltip erklärt die Wirkung), Kacheln an/aus, Gewicht (Anzeige), Knopf „Alle Vorschläge für meine Themen übernehmen (n)“ (nur bei Vorschlägen zu gewählten Themen; „Fehlende Vorschläge übernehmen (n neu)“, deaktiviert bei „Vorschläge übernommen“); eigene Themen als Liste mit Schalter, „Quellen vorschlagen“ (Dialog „Von Claude vorschlagen lassen“ mit diesem Thema), löschen; anlegen und bearbeiten im Dialog mit Kanalwahl. Im Reiter Stimmen wählt man Sprecher A und B aus den Stimmen des ElevenLabs-Kontos oder trägt eine Voice-ID ein |
| Projekte | Eine Karte je Projekt: Status, Name, Pfad, Zweck als Leitsatz, Technik/Struktur/Baustellen als Zeilen, Notizen als Text; die drei Aktionen „Notizen“ (Dialog), „Aktualisieren“, „Entfernen“ stehen als Fußleiste immer am unteren Kartenrand. „Projekt hinzufügen“ öffnet den Dialog (Ordner eintippen oder über den nativen Ordnerdialog wählen, Notizen) |
| Verbrauch | Monat wählbar; ElevenLabs und X als Füllstand gegen das Limit mit Warnmarke; Claude: Kennzahlen (Kosten, Aufrufe, Tokens, Websuchen, Dauer), Tabelle je Laufart (Podcast, Überblick, zusammen), Säulen „Kosten je Lauf“ (abgebrochene Läufe schraffiert, Flauten umrandet) und Balken „Kosten je Schritt“ (größter Posten orange); Läufe zum Aufklappen mit der Tabelle je Schritt (Tokens, Websuchen, gemeldete Kosten, Dauer) |
| Einstellungen | Drei Spalten über die volle Höhe. Links die Bereiche als Liste mit Icon, Name und Kurzfassung des Werts (z. B. „Di, Fr · 06:00“), einem orangen Punkt bei ungespeicherten Änderungen, gleitender Tintenmarke und dem Zustand („Alles gespeichert“ / „n ungespeichert“). In der Mitte Gruppen aus Zeilen: Beschriftung mit Erklärung links, Bedienelement rechts, geänderte Zeilen mit orangem Strich. Rechts eine Spalte mit dem, was daraus folgt; unter 1320 px steht sie unter dem Inhalt. Bereiche: Allgemein (Hauptschalter, Autostart, Kassettenansicht 3D/2D, Material-Ansicht, Ausgabeordner; Zustand) · Zeitplan (Wochentage, Uhrzeit, Vorlauf mit Startzeit; Woche und nächste Läufe) · Folge (Themen, Showcases, Mindestpunktzahl als Regler, Aktualität, Längen mit Minuten; „So wird die Folge“) · Überblick (Überblicks-Lauf an/aus, Uhrzeit, Wochentage, Meldungen je Kanal, Einordnungen je Tag) · Claude (Profil, Pfad, Modelle je Schritt als Segmente; Prüfen) · Stimmen (Dienst als Kacheln, Stimme A und B nebeneinander, Sprechweise, Aussprache; Hörprobe) · Zugänge (ElevenLabs, X, Reddit, GitHub, Telegram-Bot: hinterlegt ja/nein, ersetzen, entfernen) · Telegram (Hinweis mit „Anleitung öffnen“: Dialog „Telegram einrichten“ mit fünf Schritten – BotFather öffnen, Bot anlegen, Token kopieren, Token hinterlegen, Chat verbinden –, je Schritt eine gezeichnete Abbildung in Papier, Tinte und Orange, kurze Punkte und ein Hinweis, Schrittleiste zum Springen, Zurück/Weiter; Schritt 4 nimmt den Token und lässt Mitschnitt gleich Name, Beschreibung und Bild des Bots setzen, Schritt 5 verbindet; ohne Token beginnt sie vorn, mit Token beim Verbinden. Darunter Token, Chat verbinden mit Bot- und Chatname, Testnachricht, Trennen; Schalter „Folgen automatisch senden“, „Audio“, „Bericht zum Lesen“; rechts, was beim nächsten Lauf ankommt) · Limits (Monatsgrenzen, Warnschwelle als Regler; Verbrauch gegen Limit) · Über & Updates. Formularbereiche speichern über eine Leiste, die unten einfährt, sobald etwas geändert ist („n Änderungen nicht gespeichert“, Verwerfen, Speichern); Zugänge und Aussprache gelten sofort |

Dialoge: Hinzufügen und Bearbeiten (Tipp, Quelle, eigenes Thema, Projekt, Projekt-Notizen) laufen über einen modalen
Dialog. Er hebt sich beim Erscheinen aus der Seite (der harte Versatz wächst) und drückt sich beim Schließen wieder
hinein. Eine Ablehnung – der Vorprüfung oder der App – steht im Dialog, er rüttelt kurz, die Eingaben bleiben. Esc, das
Kreuz, „Abbrechen“ und ein Klick neben den Dialog schließen ihn; ein Wechsel des Bereichs auch.
Rückfragen vor Löschen, Sperren und Entfernen laufen über denselben Dialog (`confirmDialog`, Bestätigen-Knopf in
Warnfarbe), nie über `window.confirm()`: Das WebView der Avalonia-Hülle auf dem Mac zeigt keine JavaScript-Dialoge.

Ersteinrichtung (beim ersten Start, vor jedem Lauf): 1. Claude-Konto wählen + Prüfen · 2. Themen
(mind. 3) + eigene · 3. Quellen wählen (Vorschläge zu den gewählten Themen zum Anhaken wie im Dialog „Vorschläge“; „Weiter“ trägt die angehakten ein, vorher wird nichts angelegt; darüber die schon eingetragenen) · 4. Projekte (optional) · 5. Stimmen/ElevenLabs (optional,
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

## Kassette und Spieler in 3D

Mit WebGL 2 zeichnet die Oberfläche Kassette und Kassettenspieler als 3D-Modell (`js/tape3d.js`, three.js r160 unter
`js/vendor/`); ohne WebGL 2 bleiben überall die SVG-Kassetten aus `js/cassette.js` mit dem bisherigen Ablauf.

- Kassettenansicht (Einstellung `cassette3d`, Auswahl 3D/2D unter Einstellungen › Allgemein, Standard 3D): 2D verhält sich
  wie ein Gerät ohne WebGL 2, für Rechner, denen das Modell zu viel ist. three.js wird dann nicht geladen. Der Wechsel
  wirkt nach dem Speichern ohne Neustart; auf 2D gibt die Oberfläche Grafikspeicher und WebGL-Kontexte frei. Die
  Material-Ansicht behält ihren Wert und gilt wieder, sobald 3D gewählt ist.
- Stil: echte Körper, von denen nur die Kanten als Tintenlinien zu sehen sind; Flächen sind Papier. Die Strichstärke
  ist am Modell in Millimetern festgelegt und wächst mit der Kassette, damit Standbild und Körper gleich aussehen. Orange nur als Detail
  (Streifen und Marken auf dem Etikett, Ringe an Spulen und Umlenkrollen, Vorspannband, Spulenzeichen und Zierstreifen am Spieler,
  Kontrollleuchte und Pause-Zeichen im Lauf). Beschriftung als Strichschrift (`js/stroke-font.js`). Keine Texturen, kein Licht.
- Das dreistellige Zählwerk an der Klappe folgt dem Bandstand von 000 bis 999, auch beim Spulen.
  Bei leerem Spieler steht es auf 000. Die Kontrollleuchte daneben leuchtet bei Wiedergabe orange.
- Jede Spule trägt eine orange Marke, die sich mitdreht. An der festen Skala entspricht jeder Strich einem weiteren
  Viertel der Bandlänge auf der jeweiligen Spule. In der Zeichnung steht die Skala unter dem Fenster, in der
  Material-Ansicht direkt auf der Scheibe. Die Schale ist unten für den Bandlauf geöffnet und hat Griffrippen am Kopfsteg.
- Material-Ansicht (Einstellung `materialMode`, Schalter unter Einstellungen › Allgemein, Standard aus): Statt der
  Zeichnung stehen dieselben Körper als Gegenstand da, mit Farbe und Werkstoff (glänzende dunkle Schale, mattes helles
  Etikett, braunes Band, Metall an Tonkopf, Rollen, Schrauben und Buchse, heller Spieler, orange Play-Taste), einer
  Sonne von vorn links oben mit Schatten der Teile aufeinander, einer berechneten Umgebung, die sich in glänzenden
  Flächen spiegelt, klaren Scheiben in Kassetten- und Klappenfenster und einem weichen Schatten unter dem Spieler.
  Gehäuse, Platten, Tasten und Tonkopf haben gerundete Kanten, Rundungen sind glatt. Die dunkle Klappe hat eine
  Metalleinfassung um die Scheibe und eine helle Blende mit einzeln aufgesetzten Buchstaben für „MITSCHNITT“.
  Tasten, seitliche Griffe und Lautstärkerad haben erhabene Rippen. Die Vorderplatte der Kassette ist
  dort dicker und breit gerundet, das Fenster liegt vertieft, Schrauben und Umlenkrollen sitzen in Senkungen statt obenauf, die Scheibe trägt einen Lichtreflex, das Etikett wird
  nach rechts unten etwas dunkler. Die Spulen sind ein Bandwickel mit feinen Lagenringen und anisotropem Glanz quer zu den
  Ringen, darin eine helle Nabe mit gerundeten Kanten; durch das Kernloch scheint der Hintergrund. Die Werkstoffe sind fotografiert: Rauheit und
  Relief von dunklem und hellem Kunststoff, gebürstetem Metall und Papier, darüber feine Kratzer und Fingerabdrücke als
  zweite Schicht (auch auf den Scheiben). Die Bilder liegen unter `wwwroot/textures/` (ambientCG, CC0, siehe `LIZENZ.md`
  dort) und werden erst beim Einschalten der Material-Ansicht geladen; bis dahin steht die Zeichnung. Je Band liegen die
  Spuren an anderer Stelle. Die Tinten-Kanten und Umrisse entfallen. Tastenzeichen bleiben als Linien erhalten.
  Die orangefarbenen Ringe der Spulen gehören nur zur Zeichnung. Das Etikett ist ein eigenes Stück Papier mit
  Schnittkante, leichter Wölbung und einer abstehenden Ecke unten links. Es sitzt je nach Bandnummer leicht versetzt.
  Drei Farbstreifen in Gelb, Orange und Rot rahmen das Fenster und kehren unten am Spieler wieder. Die Schrift
  in Archivo liegt als leicht erhabene Farbschicht auf dem Papier.
  Abläufe und Bedienung sind dieselben. Gilt für Standbilder, Deck und Schaustück, nach dem
  Speichern ohne Neustart; die Seite bleibt Papier. Ohne WebGL 2 ändert der Schalter nichts.
- Übergang in die Material-Ansicht (beim Start mit eingeschaltetem Schalter und beim Einschalten): Zuerst steht die
  Zeichnung. Sind die Bilder der Werkstoffe geladen und war die Zeichnung einen Augenblick zu sehen, füllt sich das
  Modell in 4,6 s wie ein Gefäß mit Flüssigkeit: Ein waagrechter Spiegel im Raum steigt von unten nach oben, darunter
  steht das Material, darüber die Zeichnung. Der Spiegel ist orange, die Farbe klingt darunter über ein paar Millimeter
  ab; er schwappt beim Einlaufen hin und her, kräuselt sich und kommt zum Ende hin zur Ruhe. Neigt sich das Schaustück,
  bleibt der Spiegel waagrecht. Deck und Schaustück füllen sich gleichzeitig, die Standbilder der Liste im selben Takt
  mit gerader Kante. Ausschalten läuft in 0,9 s rückwärts. `prefers-reduced-motion`: Wechsel ohne Bewegung.
- Liste und Übersicht: Über jeder SVG-Kassette liegt ein Standbild des Modells mit Bandnummer, Datum und Bandstand; es
  entsteht erst, wenn die Reihe in Sicht kommt. Kein Anheben und keine orange Fläche beim Hover.
- Deck: ein kleiner Kassettenspieler (Klappe mit Fenster, vier Tasten oben, Lautstärkerad, Kopfhörerbuchse), eine Bühne
  für alle Folgen. Einlegen: Die Kassette hebt als 3D-Körper von ihrem Platz in der Liste ab und löst dort ihr Standbild
  ohne Wechsel ab; die Klappe federt auf, die Kassette fliegt über sie, fällt hinein und setzt kurz auf, die
  Klappe fällt zu, der Tonkopf fährt ans Band, die Aufwickelspule zieht es straff; die Kamera schaut dabei schräg von
  oben und fährt dann auf den Spieler. Gespielt wird erst auf Klick. Im Lauf drehen Spulen und Mitnehmer nach Bandstand,
  die Play-Taste ist gedrückt, beim Spulen die Spultaste. Auswerfen: Die Klappe springt auf, die Kassette steigt heraus
  und fliegt als 3D-Körper in ihr Fach zurück; erst dort übernimmt wieder das Standbild. Während eines Flugs liegt die
  Bühne über dem ganzen Fenster, der Spieler steht dabei weiter genau im Deck.
- Bei einer Folge ohne Audio entsteht nach dem Einlegen Bandsalat. Die Play-Taste rastet ein, die rechte Spule
  blockiert und der Antrieb ruckt mehrmals. Kurz steht die Kassette still. Dann springt die Klappe auf, die Taste
  löst sich und die Kassette hebt im Halter kurz ab. Die Kamera lässt über dem Spieler Platz für die Schlaufen,
  die aus dem offenen Schacht schießen, und folgt ihnen nach unten.
  Das 3,81 mm breite Band verdreht sich und fällt über den Rand der Klappe. Ein Teil bleibt im Spalt hängen.
  Die Simulation in `js/tape-spill.js` berücksichtigt die Biegung der Wicklungen, Schwerkraft, Luftwiderstand
  und Kontakte mit Klappe, Boden und anderen Bandabschnitten. Nach 2,6 Sekunden bleibt das Bild stehen.
  Die Bandnummer bestimmt die Form der Schlaufen. Beim Auswerfen zieht sich das Band wieder in den Schacht zurück.
- Kein Körper geht durch einen anderen: Beim Auswerfen ist die Klappe offen, bevor die Kassette den Rand des Schachts
  erreicht; sie steigt gerade aus der Klappe und geht erst zur Seite, wenn ihre Unterkante über der Klappe ist. Beim
  Einlegen kommt sie im hohen Bogen von oben über der Klappe an. Beim Wechsel fliegt die neue Kassette näher an der
  Kamera über die ausgeworfene hinweg, und nur der Auswurf bewegt die Klappe. Die Ebene der Liste liegt vor dem
  Spieler: Liegt ein Fach im Fenster dort, wo der Spieler steht, fliegt die Kassette vor ihm vorbei.
- Bedienung: Die fünf Tasten am Spieler (Zurückspulen, Abspielen/Pause, Vorspulen, Tempo, Auswerfen) sind die Tasten des
  Decks; Spultasten wirken, solange sie gehalten werden, das Tempo steht unter seiner Taste. Die Tastenreihe unter dem
  Spieler ist mit 3D unsichtbar und bleibt für Tastatur und Vorleser erhalten; die Taste mit Tastaturfokus trägt am
  Spieler einen orangen Strich. Ohne WebGL 2 ist die Tastenreihe wie bisher zu sehen.
- Zusammengeklapptes Deck: Die Kamera rückt an die Kassette, die Striche werden kräftiger, damit sie klein lesbar bleibt.
- `prefers-reduced-motion`: kein Ablauf, die Kassette liegt sofort im Spieler (ohne Audio: gleich mit dem Bandsalat davor).
