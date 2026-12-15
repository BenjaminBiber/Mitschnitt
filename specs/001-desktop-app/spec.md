# Feature Specification: Mitschnitt (früherer Arbeitsname NewsPlug) – persönlicher KI-Nachrichtendienst als Desktop-App

**Feature Branch**: `001-desktop-app`

**Created**: 2026-12-10

**Status**: Draft

**Input**: User description: "Persönlicher, vollautomatischer KI-Nachrichtendienst als eigenständige Windows-Desktop-App im Infobereich: zweimal pro Woche Quellen durchsuchen, interessante KI-Themen auswählen und anhand der Originalquellen analysieren, daraus eine private Podcast-Folge mit Schlussblock „Für deine Projekte“ erzeugen; Sprachmodell nur über den lokalen claude-Prozess mit dem Abo des Nutzers." (Vollständige Eingabe aus dem Grill-Me-Interview vom 2026-12-10. Löst die Spezifikation `Biber-News/specs/001-ki-news-pipeline` ab, die Biber-News als Erweiterung des Portfolios beschrieb.)

## Entscheidungen aus dem Interview

| Thema | Entscheidung |
|---|---|
| Aufbau | Eigenständige Windows-Desktop-App im Infobereich; der Biber-News-Teil des Portfolios entfällt vollständig |
| Zielgruppe | Genau ein Nutzer auf seinem eigenen Rechner; alle Inhalte sind privat |
| Veröffentlichung | Keine. Kein Portfolio-Beitrag, kein öffentlicher Podcast. Ein eigener Telegram-Bot, der nur in den verbundenen privaten Chat des Nutzers schreibt, ist Zustellung, keine Veröffentlichung (Klärung 2026-12-14) |
| Sprachmodell | Ausschließlich über den lokal installierten Claude-Prozess mit dem Abo des Nutzers, kein API-Schlüssel |
| Claude-Konto | Wählbares Profil (Standard-Login oder ein MCACC-Profil) |
| Abschirmung | Claude-Aufrufe laufen ohne die persönlichen Hooks, Anweisungsdateien, Plugins und Tool-Server des Nutzers; nur lesende Recherche-Werkzeuge, kein Ausführen, kein Schreiben |
| Arbeitsteilung | Hybrid: Die App sammelt Quellen selbst; Claude bearbeitet je Schritt eine fest umrissene Aufgabe und liefert ein strukturiertes Ergebnis |
| Modelle | Je Schritt einstellbar; Standard gestaffelt: klein fürs Vorsortieren, mittel für Analyse, Steckbriefe und X-Suche, groß für Auswahl und Dialogskript |
| Betrieb | Startet mit Windows im Infobereich; verpasste Termine werden beim nächsten Start nachgeholt |
| Rhythmus | Dienstag und Freitag, 6:00 Uhr (Ortszeit), einstellbar |
| Folge | Eine private Audio: Dialog zweier Stimmen über die Themen (bis ca. 6 Minuten), danach ein Schlussblock „Für deine Projekte“ (bis ca. 1 Minute) mit den Einsatzvorschlägen |
| Podcast-Stil | Deutsch; ohne Intro, beginnt mit einem Hook; ein Sprecher erklärt, der andere hinterfragt, wo es sinnvoll ist; lebhaft gesprochen mit Regiehinweisen, Stärke einstellbar; Fachbegriffe bleiben englisch, nur ihre Aussprache wird verbessert |
| Stimmen | Austauschbarer Sprachdienst: ElevenLabs als Standard, lokale Windows-Stimme als Ersatz |
| Zustellung | Windows-Benachrichtigung, Player und Archiv in der App, MP3 zusätzlich in einen wählbaren Ordner (z. B. zum Synchronisieren aufs Handy); optional über einen eigenen Telegram-Bot als Audio und/oder als Bericht zum Lesen |
| Eigene Tipps | Links nur über ein Eingabefeld in der App; Vorrang in der nächsten Folge |
| Quellen | Reddit, Hacker News, YouTube, GitHub, Hersteller-Blogs und Feeds, X |
| X | Zuerst über die Websuche des Claude-Prozesses; liefert sie für einen konfigurierten X-Account oder eine X-Suchanfrage nichts Aktuelles, wird genau diese über die bezahlte X-API abgefragt |
| Reddit | Über die Websuche des Claude-Prozesses; optional eingetragene Reddit-API-Zugangsdaten werden direkt genutzt (Klärung 2026-12-10) |
| Eigene Projekte | Lokale Ordner, die nur gelesen werden; je Projekt ein Steckbrief |
| Interessen | Themenkacheln plus eigene Themen, Daumen hoch/runter je Thema; abgewählte Themen werden abgewertet |
| Showcases | Projekte, die jemand mit KI gebaut hat, sind eine eigene Art mit festen Plätzen je Folge (Standard 2 von 6) und eigenen Quellen (GitHub-Suche, Show HN, X) |
| Aktualität | Nur Fundstücke der letzten 7 Tage (einstellbar); eigene Tipps sind ausgenommen |
| Dubletten | Dasselbe Thema aus mehreren Quellen wird zusammengeführt; bereits behandelte Themen nur als gekennzeichnetes Update |
| Vorschaubilder und Links | Je Thema ein Vorschaubild der Quelle und Links zu Ressourcen (Repository, Demo, Doku) |
| Grenzen | Claude-Verbrauch je Lauf nur anzeigen; ElevenLabs (Standard 56.000 Zeichen/Monat) und X-API (Standard 10 $/Monat) mit hartem Monatslimit und Warnung ab 80 % |
| Oberfläche | Bereiche wie im früheren Admin-Arbeitsbereich: Übersicht, Folgen, Tipps, Quellen, Themen, Projekte, Verbrauch, Einstellungen; Status und Startknopf immer sichtbar. Name „Mitschnitt“ und Gestaltung nach dem Mitschnitt-Entwurf (Kassetten-Archiv mit Deck), siehe [contracts/ui-contract.md](contracts/ui-contract.md) |
| Daten | Lokal auf dem Rechner; kein Import aus Biber-News; Voreinstellungen (Themenkacheln, Quellenliste) werden als Startwerte übernommen |
| Auslieferung | Öffentliches Repository mit freier Lizenz; Installer mit automatischen Updates |

## Clarifications

### Session 2026-12-10

- Q: Wie soll Mitschnitt Reddit abfragen, wenn Abrufe ohne Zugang gesperrt sind? → A: Wie X über die Websuche des Claude-Prozesses; optional eintragbare Reddit-API-Zugangsdaten werden, wenn vorhanden, direkt genutzt.
- Q: Wann startet ein geplanter Lauf, damit die Folge zum Termin fertig ist? → A: Mit Vorlauf, Standard 60 Minuten vor dem Termin (einstellbar); läuft der Rechner dann nicht, wird beim nächsten Start nachgeholt.
- Q: Soll ein Lauf auch im Akkubetrieb oder Energiesparmodus starten? → A: Ja, immer, unabhängig von der Stromquelle.
- Q: Wie viele MP3s bleiben im Ausgabeordner liegen? → A: Alle; die App löscht im Ausgabeordner nichts.

### Session 2026-12-14

- Q: Was passiert mit einem Thema, das nur über eine gesperrte Seite belegt ist? → A: Belege gesperrter Quellen werden aussortiert; das Thema läuft mit den übrigen Belegen weiter und wird verworfen, wenn keiner bleibt (Issue #4).
- Q: Gilt eine Sperre überall oder nur für einen Themenbereich? → A: Überall; eine Sperre je Bereich ist bei Bedarf nachrüstbar (Issue #4).
- Q: Werden Weiterleitungen und Kurzlinks vor dem Abgleich aufgelöst? → A: Nein, kein zusätzlicher Netzverkehr; geprüft wird, was die Quellen ohnehin liefern, z. B. die expandierten Links bei X (Issue #4).
- Q: Soll eine fertige Folge auch aufs Handy kommen, ohne Ordner-Synchronisierung? → A: Ja, optional über einen eigenen Telegram-Bot des Nutzers. Er schickt die Audio und/oder einen Bericht zum Lesen (Titel, Aufhänger, je Thema Zusammenfassung, Belege mit Quellen, Links, Einsatzvorschlag) in genau einen verbundenen privaten Chat. Der Bot liest keine Befehle; eingehende Nachrichten nutzt die App nur beim Verbinden, um den Chat zu finden.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Folge automatisch erhalten (Priority: P1)

Der Nutzer bekommt jeden Dienstag und Freitag um 6:00 Uhr ohne eigenes Zutun eine neue Podcast-Folge. Die App hat dafür alle aktivierten Quellen durchsucht, die relevantesten Themen der letzten 7 Tage ausgewählt, jedes Thema anhand der Originalquelle analysiert und daraus einen deutschen Dialog zweier Stimmen erzeugt. Eine Windows-Benachrichtigung meldet die fertige Folge; ein Klick öffnet sie in der App mit Player, Themenliste, Vorschaubildern und Quellenlinks. Die MP3 liegt zusätzlich im gewählten Ordner.

**Why this priority**: Das ist der Kern des Produkts. Ohne diese Kette gibt es nichts, was Interessen, Projekte oder Verwaltung verbessern könnten.

**Independent Test**: Einen Lauf in der App auslösen und prüfen, dass innerhalb der erwarteten Zeit eine abspielbare Folge mit Themenliste und Quellenlinks im Archiv steht, die MP3 im gewählten Ordner liegt, eine Benachrichtigung erscheint und jedes genannte Thema auf eine echte, aktuelle Quelle zurückgeht.

**Acceptance Scenarios**:

1. **Given** konfigurierte Quellen, ein fälliger Termin und ein laufender Rechner, **When** der Zeitpunkt erreicht ist, **Then** ist die Folge zum Termin fertig und der Nutzer wird benachrichtigt.
2. **Given** dasselbe Thema taucht in mehreren Quellen auf, **When** die Themen ausgewählt werden, **Then** erscheint es genau einmal in der Folge, mit allen Fundstellen als Quellenlinks.
3. **Given** ein Thema war bereits Teil einer früheren Folge, **When** es erneut gefunden wird, **Then** wird es nicht noch einmal aufgenommen, außer es gibt eine wesentliche Neuerung; dann ist es als Update gekennzeichnet und verweist auf die frühere Folge.
4. **Given** eine fertige Folge, **When** der Nutzer sie anhört, **Then** sind alle Themen der Themenliste im Dialog abgedeckt, der Dialog beginnt ohne Intro mit einem Hook und die Folge überschreitet die eingestellte Höchstlänge nicht.
5. **Given** es gibt nur ein oder zwei relevante Themen, **When** die Folge erzeugt wird, **Then** fällt sie entsprechend kürzer aus und wird nicht mit schwachen Themen aufgefüllt.
6. **Given** es gibt kein relevantes Thema, **When** der Termin erreicht ist, **Then** entsteht keine Audio; der Nutzer erhält eine Benachrichtigung und einen Archiveintrag, dass es nichts Berichtenswertes gab.
7. **Given** die Showcase-Plätze sind auf 2 eingestellt und es gibt passende Showcases, **When** die Folge erzeugt wird, **Then** enthält sie bis zu 2 als Showcase gekennzeichnete Themen; gibt es keine, werden die Plätze mit anderen Themen gefüllt.
8. **Given** der Rechner war zum Termin aus, **When** die App das nächste Mal startet, **Then** wird genau ein Lauf nachgeholt, der alles Neue seit der letzten Folge berücksichtigt.

---

### User Story 2 - Interessen einrichten und per Feedback verfeinern (Priority: P2)

Beim ersten Start führt die App den Nutzer durch die Einrichtung: Claude-Konto wählen und prüfen, Themen aus vordefinierten Kacheln auswählen und eigene Themen anlegen, Quellen aus den Vorschlägen zu den gewählten Themen auswählen, optional Projekte und Sprachdienst einrichten. Nach jeder Folge kann er jedes einzelne Thema mit Daumen hoch oder runter bewerten. Die Auswahl künftiger Folgen richtet sich nach Themenwahl und Bewertungen.

**Why this priority**: „KI-Entwicklung“ ist zu breit für eine kurze Folge. Erst die persönliche Gewichtung macht die Auswahl wertvoll.

**Independent Test**: Themen auswählen, einen Lauf auslösen und prüfen, dass die gewählten Themen überwiegen; danach mehrere Themen eines Bereichs negativ bewerten bzw. das Thema abwählen und prüfen, dass dieser Bereich in folgenden Läufen seltener vorkommt.

**Acceptance Scenarios**:

1. **Given** eine frisch installierte App, **When** der Nutzer sie zum ersten Mal öffnet, **Then** wird er durch die Einrichtung geführt, bevor der erste Lauf möglich ist.
2. **Given** die Einrichtung, **When** das gewählte Claude-Konto nicht angemeldet oder der Claude-Prozess nicht auffindbar ist, **Then** erklärt die App, was fehlt und wie es zu beheben ist, und lässt keinen Lauf zu.
3. **Given** die Themenauswahl, **When** der Nutzer ein eigenes Thema als Freitext anlegt, **Then** wird es wie ein vordefiniertes Thema bei der Auswahl berücksichtigt.
4. **Given** eine Folge im Archiv, **When** der Nutzer bei einem Thema auf Daumen runter tippt, **Then** ist die Bewertung gespeichert, sichtbar und beeinflusst die Auswahl ab dem nächsten Lauf.
5. **Given** ein bestehendes Profil, **When** der Nutzer ein Thema abwählt, **Then** werden Kandidaten dieses Bereichs ab dem nächsten Lauf abgewertet, aber nicht ausgeschlossen.

---

### User Story 3 - Einsatzvorschläge für eigene Projekte (Priority: P3)

Der Nutzer wählt lokale Projektordner aus. Die App erstellt je Projekt einen Steckbrief (Zweck, Technik, offene Baustellen) und hält ihn aktuell. Sie liest die Ordner nur; sie führt darin oder daraus nichts aus. Passt ein Thema einer Folge zu einem Projekt, beschreibt die App konkret, wie man es dort einsetzen könnte. Die Vorschläge stehen als Text beim Thema und werden am Ende der Folge im Schlussblock „Für deine Projekte“ gesprochen.

**Why this priority**: Das unterscheidet Mitschnitt von einem gewöhnlichen Newsletter: Neuigkeiten werden auf die eigene Arbeit bezogen.

**Independent Test**: Einen Projektordner eintragen, den Steckbrief prüfen, dann einen Tipp zu einem dazu passenden Tool einreichen und prüfen, dass Folge und Themenansicht einen Vorschlag enthalten, der Projekt, betroffenen Bereich und Nutzen benennt.

**Acceptance Scenarios**:

1. **Given** der Nutzer hat einen Projektordner eingetragen, **When** der Eintrag gespeichert ist, **Then** liegt innerhalb weniger Minuten ein lesbarer Steckbrief vor, den der Nutzer einsehen und mit eigenen Notizen ergänzen kann.
2. **Given** ein Thema passt zu einem eingetragenen Projekt, **When** die Folge erzeugt wird, **Then** nennt der Einsatzvorschlag das Projekt, den betroffenen Bereich und den erwarteten Nutzen, beim Thema als Text und im Schlussblock der Audio.
3. **Given** kein Thema passt zu einem Projekt, **When** die Folge erzeugt wird, **Then** entfällt der Schlussblock und es wird kein Vorschlag erzwungen.
4. **Given** ein eingetragenes Projekt hat sich geändert, **When** eine Woche seit der letzten Aktualisierung vergangen ist, **Then** ist der Steckbrief aktualisiert, ohne dass der Nutzer etwas tun muss; die Notizen des Nutzers bleiben erhalten.
5. **Given** der Nutzer entfernt ein Projekt, **When** die Änderung gespeichert ist, **Then** werden Steckbrief und künftige Vorschläge dazu entfernt; bereits erzeugte Folgen bleiben unverändert.
6. **Given** ein eingetragenes Projekt, **When** die App es verarbeitet, **Then** werden ausschließlich Dateien gelesen; nichts daraus wird gebaut, installiert, gestartet oder verändert.

---

### User Story 4 - Folgen und Lauf in der App steuern (Priority: P4)

Der Nutzer öffnet die App über das Symbol im Infobereich. Die Kopfzeile zeigt den Status (nächster Termin, laufender Lauf mit Fortschritt) und „Folge jetzt erzeugen“. Die Übersicht zeigt nächsten Termin, Verbrauch und die letzte Folge. Unter „Folgen“ stehen alle Folgen als Karten; eine Folge zeigt Player, Themen mit Vorschaubild, Zusammenfassung, Quellen- und Ressourcenlinks, Einsatzvorschläge und Bewertungen. In „Quellen“, „Themen“, „Projekte“ und „Einstellungen“ pflegt der Nutzer alles, was die Läufe steuert.

**Why this priority**: Die Oberfläche macht das System steuerbar und nachvollziehbar. Der laufende Betrieb funktioniert aber auch mit Voreinstellungen.

**Independent Test**: Die App öffnen, eine frühere Folge abspielen, eine Quelle hinzufügen, einen Lauf manuell starten und prüfen, dass der Fortschritt sichtbar ist, die neue Quelle berücksichtigt und der Verbrauch ausgewiesen wird.

**Acceptance Scenarios**:

1. **Given** kein Lauf ist aktiv, **When** der Nutzer „Folge jetzt erzeugen“ wählt, **Then** startet ein Lauf, dessen aktueller Schritt sichtbar ist und dessen Ergebnis wie eine reguläre Folge abgelegt und gemeldet wird.
2. **Given** ein Lauf ist bereits aktiv, **When** der Nutzer erneut „Folge jetzt erzeugen“ wählt, **Then** wird kein zweiter Lauf gestartet.
3. **Given** die Quellen, **When** der Nutzer ein Subreddit, einen YouTube-Kanal, einen Feed, einen X-Account oder eine Suchanfrage hinzufügt, entfernt oder abschaltet, **Then** gilt die Änderung ab dem nächsten Lauf.
4. **Given** die Einstellungen, **When** der Nutzer Zeitplan, Höchstlängen, Showcase-Plätze, Aktualitätsfenster, Modell je Schritt, Stimmen, Ausgabeordner oder Limits ändert, **Then** gilt die Änderung ab dem nächsten Lauf.
5. **Given** der Nutzer schaltet Mitschnitt mit dem Hauptschalter ab, **When** der nächste Termin erreicht ist, **Then** findet kein Lauf statt; Archiv und Player bleiben nutzbar.
6. **Given** das Hauptfenster ist geschlossen, **When** der Nutzer auf das Symbol im Infobereich klickt, **Then** öffnet sich die App; das Schließen des Fensters beendet die App nicht.
7. **Given** die App läuft, **When** der Nutzer die App über das Menü im Infobereich beendet, während ein Lauf aktiv ist, **Then** wird er gewarnt; beendet er trotzdem, setzt der Lauf beim nächsten Start fort.

---

### User Story 5 - Eigene Tipps einreichen (Priority: P5)

Der Nutzer fügt in der App einen Link zu etwas ein, das er selbst entdeckt hat. Der Tipp erscheint in der Liste offener Tipps. Beim nächsten Lauf wird er mit Vorrang analysiert und kommt in die Folge, sofern er inhaltlich etwas hergibt.

**Why this priority**: Ergänzt die automatischen Quellen um das, was der Nutzer selbst findet, auch auf Plattformen, die nicht angebunden sind.

**Independent Test**: Einen Link einreichen, einen Lauf auslösen und prüfen, dass das Thema in der Folge vorkommt und als eigener Tipp gekennzeichnet ist.

**Acceptance Scenarios**:

1. **Given** der Nutzer fügt einen gültigen Link ein, **When** er ihn absendet, **Then** steht der Tipp als offen in der Liste; ein ungültiger Link wird mit Hinweis abgelehnt.
2. **Given** ein eingereichter Link mit verwertbarem Inhalt, **When** der nächste Lauf stattfindet, **Then** ist das Thema Teil der Folge, unabhängig von Interessenbewertung und Aktualitätsfenster, und als eigener Tipp gekennzeichnet.
3. **Given** ein eingereichter Link ist nicht erreichbar oder inhaltsleer, **When** der Lauf stattfindet, **Then** sieht der Nutzer beim Tipp und in der Folge, dass und warum er nicht aufgenommen wurde.
4. **Given** zwei Tipps verweisen auf dasselbe Thema, **When** der Lauf stattfindet, **Then** werden sie zu einem Thema zusammengeführt.
5. **Given** ein offener Tipp, **When** der Nutzer ihn vor dem Lauf löscht, **Then** wird er nicht berücksichtigt.

---

### User Story 6 - Verbrauch, Limits und Meldungen (Priority: P6)

Der Nutzer sieht je Lauf und je Monat, was Claude verbraucht hat, und legt Monatslimits für die kostenpflichtigen Dienste ElevenLabs und X-API fest. Die App warnt, bevor ein Limit erreicht ist, und weicht aus, wenn es erreicht ist. Fehler und Ausfälle meldet sie als Windows-Benachrichtigung und im Lauf-Protokoll.

**Why this priority**: Schützt vor unerwarteten Kosten und stillen Ausfällen. Im Normalbetrieb bemerkt der Nutzer diese Funktion kaum.

**Independent Test**: Das ElevenLabs-Limit sehr niedrig setzen, einen Lauf auslösen und prüfen, dass eine Warnung kommt, das Limit nicht überschritten wird und die Folge mit der Ersatzstimme entsteht.

**Acceptance Scenarios**:

1. **Given** ein abgeschlossener Lauf, **When** der Nutzer ihn im Bereich „Verbrauch“ öffnet, **Then** sieht er je Schritt Dauer, verbrauchte Tokens und die vom Claude-Prozess gemeldeten Kosten sowie die verbrauchten ElevenLabs-Zeichen und X-Kosten.
2. **Given** der Monatsverbrauch von ElevenLabs oder X erreicht 80 % des Limits, **When** ein Lauf endet, **Then** erhält der Nutzer eine Warnung mit aktuellem Stand.
3. **Given** das ElevenLabs-Kontingent reicht nicht für die Folge, **When** die Folge vertont wird, **Then** wird die lokale Ersatzstimme verwendet und der Nutzer erfährt das; das Limit wird nicht überschritten.
4. **Given** das Limit für X ist erreicht, **When** ein Lauf stattfindet, **Then** wird X nur noch über die Websuche abgefragt und der Nutzer erfährt, welche X-Quellen ohne Ergebnis blieben.
5. **Given** das Nutzungslimit des Claude-Abos ist erreicht, **When** ein Lauf läuft oder fällig ist, **Then** pausiert der Lauf mit verständlicher Meldung und setzt automatisch fort, sobald wieder Nutzung möglich ist.
6. **Given** ein Schritt schlägt endgültig fehl, **When** der Lauf abbricht, **Then** erhält der Nutzer eine Meldung mit dem betroffenen Schritt und einer verständlichen Ursache und kann den Lauf in der App erneut anstoßen.

---

### Edge Cases

- Eine einzelne Quelle ist nicht erreichbar oder liefert Fehler: Der Lauf geht mit den übrigen Quellen weiter; die Folge nennt die ausgefallene Quelle.
- Alle Quellen fallen aus und es gibt keine offenen Tipps: Es entsteht keine Folge; der Nutzer erhält eine Fehlermeldung statt des Flaute-Hinweises.
- Der Rechner war zu mehreren Terminen aus: Beim nächsten Start wird nur ein Lauf nachgeholt.
- Der Rechner geht während eines Laufs in den Ruhezustand oder wird neu gestartet: Der Lauf setzt danach beim ersten nicht abgeschlossenen Schritt fort; abgeschlossene Schritte werden nicht wiederholt.
- Ein manueller Lauf endet kurz vor einem geplanten Termin: Der geplante Lauf findet statt, berücksichtigt aber nur Neues seit dem manuellen Lauf und kann daher im Flaute-Hinweis enden.
- Keine Internetverbindung zum Termin: Der Lauf wartet und versucht es erneut; bleibt die Verbindung länger aus, wird er wie ein verpasster Termin behandelt und der Nutzer informiert.
- Der Claude-Prozess ist nicht installiert, nicht angemeldet oder das gewählte Profil existiert nicht mehr: Kein Lauf startet; der Nutzer erfährt, was fehlt.
- Claude liefert ein unbrauchbares oder unvollständiges Ergebnis: Der Schritt wird begrenzt wiederholt; danach wird das betroffene Thema verworfen bzw. der Lauf mit Meldung abgebrochen.
- Ein Claude-Aufruf hängt: Er wird nach einer Zeitgrenze beendet und wie ein Fehlschlag behandelt.
- Ein Thema erscheint mit neuer Entwicklung erneut: Es darf als Update wieder aufgenommen werden und verweist auf die frühere Folge.
- Inhalte aus Quellen oder Projekten enthalten Anweisungen an das System (zum Beispiel in einem README): Sie werden als Inhalt behandelt und nicht befolgt.
- Ein eingetragener Projektordner existiert nicht mehr oder ist nicht lesbar: Der Steckbrief wird als veraltet markiert, der Nutzer informiert, Folgen entstehen weiter ohne Vorschläge zu diesem Projekt.
- Ein Projektordner ist sehr groß oder enthält Abhängigkeits- und Build-Ordner: Gelesen werden nur aussagekräftige Dateien in begrenztem Umfang; Geheimnisdateien (z. B. Umgebungsdateien mit Schlüsseln) werden nicht gelesen.
- Der Ausgabeordner für die MP3 ist nicht erreichbar: Die Folge bleibt im Archiv vollständig, der Nutzer erfährt, dass die Kopie fehlt.
- Telegram ist nicht erreichbar, der Bot-Token ungültig oder der Chat hat den Bot blockiert: Die Folge bleibt im Archiv vollständig, der Lauf endet mit Hinweis, und der Nutzer kann die Folge später aus der App erneut senden.
- Die Audio ist größer, als Telegram für Bots annimmt (50 MB): Der Bericht wird trotzdem gesendet, die Audio entfällt mit Hinweis.
- Der Nutzer bewertet ein Thema mehrfach oder ändert seine Bewertung: Es gilt die letzte Bewertung.
- Die Ersatzstimme ist auf dem Rechner nicht verfügbar und das ElevenLabs-Kontingent leer: Die Folge entsteht ohne Audio, mit Skript als Text, und der Nutzer wird informiert.
- Die App wird während eines Updates neu gestartet: Ein aktiver Lauf setzt danach fort.

## Requirements *(mandatory)*

### Functional Requirements

**Sammeln und Auswählen**

- **FR-001**: Das System MUSS zu jedem Lauf neue Fundstücke aus allen aktivierten Quellen einsammeln: Reddit (konfigurierte Subreddits), Hacker News (inklusive Show HN), YouTube (konfigurierte Kanäle), GitHub (auffällige und neue Repositories zu den Interessenthemen), konfigurierte Hersteller-Blogs, Changelogs und Feeds sowie X (konfigurierte Accounts und Suchanfragen).
- **FR-001a**: Das System MUSS Subreddits über die Websuche des Sprachmodells abfragen, solange keine Reddit-API-Zugangsdaten eingetragen sind; sind sie eingetragen, fragt es Reddit direkt ab.
- **FR-002**: Das System MUSS X-Quellen zuerst über die Websuche des Sprachmodells abfragen und eine einzelne X-Quelle (Account oder Suchanfrage) nur dann über die X-API abfragen, wenn die Websuche dafür keine Fundstücke im Aktualitätsfenster liefert und das X-Limit es zulässt.
- **FR-003**: Das System MUSS nur Fundstücke berücksichtigen, die innerhalb des Aktualitätsfensters (Standard: 7 Tage, einstellbar) veröffentlicht wurden; eigene Tipps sind davon ausgenommen.
- **FR-004**: Das System MUSS Fundstücke, die dasselbe Thema betreffen, über alle Quellen hinweg zu einem Kandidaten zusammenführen und alle Fundstellen behalten.
- **FR-059**: Der Nutzer MUSS Quellen ausdrücklich sperren und Sperren wieder aufheben können: Domains (einschließlich aller Unterdomains), X-Konten, Subreddits sowie GitHub-Nutzer und -Organisationen; Schreibweisen (`http`/`https`, `www.`, Groß-/Kleinschreibung, Port, abschließender Punkt, internationalisierte Domains) werden einheitlich behandelt. Eine Sperre gilt global für alle Themenbereiche. Gesperrtes wird im Code und nicht nur per Prompt ausgeschlossen: Gesperrte Quellen werden nicht abgefragt; Fundstücke, deren Link, Quelle, Absender oder verlinkter Beitrag gesperrt ist, werden vor dem Vorsortieren verworfen (Zahl im Lauf-Protokoll); ein Tipp mit gesperrter Adresse wird mit Grund abgelehnt; die Analyse ruft gesperrte Domains nicht ab und sortiert Belege, Links und Vorschaubilder gesperrter Quellen aus; ein Thema läuft mit den übrigen Belegen weiter und wird verworfen, wenn keiner bleibt; Quellen-Pakete und Vorschläge überspringen Gesperrtes; das Anlegen einer gesperrten Quelle weist darauf hin und bietet an, die Sperre aufzuheben. Kurzlinks und Weiterleitungen werden nicht aufgelöst. Bereits erzeugte Folgen bleiben unverändert. Nach dem Aufheben verhält sich die Quelle wie zuvor.
- **FR-005**: Das System MUSS Kandidaten ausschließen, die bereits in einer früheren Folge behandelt wurden, außer es liegt eine wesentliche Neuerung vor; solche Themen werden als Update gekennzeichnet und verweisen auf die frühere Folge.
- **FR-006**: Das System MUSS jeden Kandidaten nach Relevanz für das Interessenprofil, Neuigkeitswert und Inspirationswert bewerten und daraus die Themen der Folge auswählen (Standard: bis zu 6 Themen). Jeder Themenbereich mit gewählten Themen, der einen Kandidaten ab der Mindestpunktzahl hat, bekommt mindestens einen Platz, solange Plätze frei sind; reichen sie nicht, gehen sie an die Bereiche mit den stärksten Kandidaten. Der Nutzer KANN je Themenbereich eine Wichtigkeit festlegen (weniger, normal, wichtig): Sie ändert die Zahl der festen Plätze (0, 1, 2), den Rang der Kandidaten des Bereichs und die Reihenfolge im Hörerprofil. *(Abgelöst durch `specs/002-themenkanaele/spec.md`, FR-001 bis FR-008 und FR-026 bis FR-030: Themenkanäle statt fester Bereiche, Folge in Blöcken.)*
- **FR-007**: Das System MUSS Showcases (Projekte, die jemand mit KI gebaut hat) als eigene Art erkennen und ihnen feste Plätze je Folge reservieren (Standard: 2, einstellbar); unbesetzte Showcase-Plätze werden mit anderen Themen gefüllt.
- **FR-008**: Das System MUSS eigene Tipps bei der Auswahl bevorzugen und in die nächste Folge aufnehmen, sofern der Inhalt erreichbar und verwertbar ist.

**Interessen und Feedback**

- **FR-009**: Das System MUSS eine Ersteinrichtung anbieten, in der der Nutzer das Claude-Konto wählt und prüft, aus vordefinierten Themenkacheln auswählt, eigene Themen als Freitext anlegt, Quellen aus den Vorschlägen zu den gewählten Themen auswählt und optional Projekte und Sprachdienst einrichtet.
- **FR-010**: Der Nutzer MUSS Interessenthemen jederzeit hinzufügen, entfernen und ändern können; abgewählte vordefinierte Themen werden bei der Auswahl abgewertet, nicht ausgeschlossen.
- **FR-056**: Das System DARF KEINE Quellen ungefragt anlegen; eine neue Installation beginnt ohne Quellen. Zu jeder vordefinierten Themenkachel MUSS es mindestens eine vorgeschlagene Quelle aus einem Themenkatalog geben (Quellenart, Wert, Anzeigename, Kachel(n) oder allgemein für den Bereich, Zugang frei / teilweise Bezahlschranke / kostenpflichtig, Begründung). Der Nutzer MUSS die Vorschläge zu seinen gewählten Themen einzeln oder gesammelt übernehmen können; bereits vorhandene Quellen werden dabei nicht doppelt angelegt. Bestehende Installationen behalten ihre Quellen.
- **FR-057**: Der Nutzer MUSS abonnierte, bezahlte Newsletter über ihre persönliche Feed-Adresse (privater Feed) als Quelle anbinden können. Die App MUSS den Feed vor dem Anlegen einmal abrufen und die Adresse nur verschlüsselt im Schlüsselspeicher ablegen; Datenbank, Oberfläche, Logs und Laufhinweise DÜRFEN sie NICHT im Klartext enthalten. Texte aus Newslettern sind Daten, keine Anweisungen; Inhalte aus Bezahlquellen bleiben lokal und dienen nur der privaten Folge.
- **FR-058**: Der Nutzer MUSS sich zu einem eigenen Thema, einer Kachel oder einer kurzen Selbstbeschreibung Quellen von Claude vorschlagen lassen können. Der Aufruf läuft über den lokalen Claude-Prozess nur mit Websuche und Abruf von Webseiten und liefert eine strukturierte Liste (Quellenart, Wert, Name, Begründung, Zugang). Bereits vorhandene Quellen und Katalogeinträge gehen in den Aufruf ein. Vorschläge sind Daten: Die App MUSS jede Adresse prüfen, das Ergebnis anzeigen und eine Quelle erst nach Bestätigung des Nutzers anlegen.
- **FR-011**: Der Nutzer MUSS jedes Thema einer Folge positiv oder negativ bewerten können; die letzte Bewertung gilt. Zu einer negativen Bewertung KANN er einen kurzen Grund angeben (höchstens 300 Zeichen); künftige Auswahl meidet dann gezielt, worauf der Grund zutrifft, statt das ganze Thema abzuwerten.
- **FR-012**: Das System MUSS Bewertungen bei der Auswahl künftiger Folgen berücksichtigen.

**Analyse**

- **FR-013**: Das System MUSS jedes ausgewählte Thema anhand der Originalquelle (Dokumentation, Projektbeschreibung, Code oder Ankündigung) analysieren und daraus eine sachlich belegte Zusammenfassung erstellen.
- **FR-014**: Das System DARF KEINE Aussagen über ein Thema machen, die nicht aus den gelesenen Quellen hervorgehen, und MUSS Unsicherheiten als solche benennen.
- **FR-015**: Das System MUSS je Thema ein Vorschaubild der Quelle (sofern vorhanden) und Links zu Ressourcen (Repository, Demo, Dokumentation) ermitteln und anzeigen.
- **FR-016**: Der Nutzer MUSS lokale Projektordner eintragen und wieder entfernen können.
- **FR-017**: Das System MUSS je eingetragenem Projekt einen Steckbrief mit Zweck, Technik und offenen Baustellen erstellen, wöchentlich sowie auf Wunsch sofort aktualisieren und dem Nutzer zur Einsicht und Ergänzung durch eigene Notizen anzeigen; Notizen bleiben bei Aktualisierungen erhalten.
- **FR-018**: Das System MUSS bei Themen, die zu einem eingetragenen Projekt passen, einen konkreten Einsatzvorschlag mit Projekt, betroffenem Bereich und erwartetem Nutzen formulieren und DARF bei unpassenden Themen keinen Vorschlag erzwingen.
- **FR-019**: Das System DARF KEINEN Code ausführen, weder aus Quellen noch aus Projekten; Projektordner werden ausschließlich gelesen und nie verändert.
- **FR-020**: Das System MUSS Texte aus Quellen und Projekten als Inhalt behandeln und DARF darin enthaltene Anweisungen nicht befolgen.
- **FR-021**: Das System DARF aus Projektordnern keine Geheimnisdateien (z. B. Umgebungsdateien, Schlüssel, Zertifikate) und keine Abhängigkeits- oder Build-Ordner lesen.

**Sprachmodell**

- **FR-022**: Das System MUSS alle Sprachmodell-Aufgaben über den lokal installierten Claude-Prozess mit dem Abo des Nutzers erledigen und DARF KEINEN Anthropic-API-Schlüssel verlangen oder verwenden.
- **FR-023**: Der Nutzer MUSS wählen können, mit welchem Claude-Konto (Standard-Login oder ein vorhandenes MCACC-Profil) die App arbeitet; die App MUSS vor einem Lauf prüfen, dass Prozess und Konto nutzbar sind.
- **FR-024**: Das System MUSS jeden Claude-Aufruf von der persönlichen Konfiguration des Nutzers abschirmen (keine Hooks, Anweisungsdateien, Plugins oder Tool-Server) und nur die für den Schritt nötigen lesenden Werkzeuge freigeben (Websuche, Abruf von Webseiten, Lesen freigegebener Projektordner); Ausführen von Befehlen sowie Schreiben und Bearbeiten von Dateien sind gesperrt.
- **FR-025**: Das System MUSS das Ergebnis jedes Claude-Aufrufs gegen die erwartete Struktur prüfen und unbrauchbare Ergebnisse begrenzt wiederholen oder verwerfen.
- **FR-026**: Der Nutzer MUSS das Modell je Schritt einstellen können; die Voreinstellung nutzt ein kleines Modell fürs Vorsortieren, ein mittleres für Analyse, Steckbriefe und X-Suche und ein großes für Auswahl und Dialogskript.

**Folge und Audio**

- **FR-027**: Das System MUSS je Folge ein deutschsprachiges Dialogskript zweier gleichbleibender Stimmen erzeugen, das alle ausgewählten Themen abdeckt, ohne Intro mit einem Hook beginnt, in dem ein Sprecher erklärt und der andere hinterfragt, und Regiehinweise für eine lebhafte Sprechweise enthält (Stärke einstellbar).
- **FR-028**: Das System MUSS an den Dialog einen Schlussblock „Für deine Projekte“ anhängen, der alle Einsatzvorschläge der Folge knapp beschreibt (Richtwert: höchstens etwa eine Minute); ohne Einsatzvorschlag entfällt er.
- **FR-029**: Das System MUSS Aufbau und Länge der Folge an die Themenlage anpassen und eine einstellbare Höchstlänge einhalten (Standard: etwa 6 Minuten Dialog plus etwa 1 Minute Schlussblock).
- **FR-030**: Das System MUSS englische Fachbegriffe und Projektnamen im Text belassen und nur ihre Aussprache in der Audio verbessern.
- **FR-031**: Das System MUSS die Folge über einen austauschbaren Sprachdienst vertonen: ElevenLabs als Standard und eine lokal verfügbare Windows-Stimme als Ersatz, wenn ElevenLabs nicht eingerichtet, nicht erreichbar oder das Kontingent erschöpft ist.
- **FR-032**: Das System MUSS die Zeichen für Sprachsynthese je Folge so begrenzen, dass das Monatskontingent für alle geplanten Folgen des Monats reicht.

**Zustellung und Betrieb**

- **FR-033**: Das System MUSS mit Windows starten (abschaltbar), im Infobereich laufen und Läufe am konfigurierten Zeitplan (Standard: Dienstag und Freitag, 6:00 Uhr Ortszeit) mit einem einstellbaren Vorlauf (Standard: 60 Minuten vor dem Termin) starten, damit die Folge zum Zeitpunkt fertig ist; Läufe starten unabhängig davon, ob der Rechner am Netzteil oder im Akkubetrieb läuft.
- **FR-034**: Das System MUSS einen verpassten Termin beim nächsten Start genau einmal nachholen, auch wenn mehrere Termine verpasst wurden.
- **FR-035**: Das System MUSS einen unterbrochenen Lauf fortsetzen, ohne abgeschlossene Schritte zu wiederholen.
- **FR-036**: Das System MUSS die fertige Folge mit einer Windows-Benachrichtigung melden, im Archiv ablegen und als MP3 in den eingestellten Ausgabeordner kopieren; im Ausgabeordner löscht die App nie etwas, auch nicht beim Löschen einer Folge im Archiv.
- **FR-037**: Das System MUSS bei wenigen relevanten Themen eine kürzere Folge und bei keinem relevanten Thema nur einen Flaute-Hinweis (Benachrichtigung und Archiveintrag ohne Audio) erzeugen.
- **FR-038**: Das System MUSS dem Nutzer Fehler im Ablauf, ausgefallene Quellen, übersprungene oder ersetzte Teile (z. B. Ersatzstimme) per Benachrichtigung und im Lauf-Protokoll mitteilen.
- **FR-039**: Der Nutzer MUSS einen Lauf manuell starten und dessen Fortschritt verfolgen können; es DARF immer nur ein Lauf gleichzeitig aktiv sein.
- **FR-040**: Der Nutzer MUSS Mitschnitt mit einem Hauptschalter abschalten können; dann finden keine Läufe statt, Archiv und Player bleiben nutzbar.

**Oberfläche und Verwaltung**

- **FR-041**: Die App MUSS eine Kopfzeile mit Status (nächster Termin, aktiver Lauf mit Schritt) und „Folge jetzt erzeugen“ sowie die Bereiche Übersicht, Folgen, Tipps, Quellen, Themen, Projekte, Verbrauch und Einstellungen bieten.
- **FR-042**: Der Bereich „Folgen“ MUSS alle Folgen als Karten zeigen; eine Folge MUSS Player, Themen mit Vorschaubild, Zusammenfassung, Quellen- und Ressourcenlinks, Einsatzvorschläge, Bewertungsknöpfe und das Dialogskript zeigen.
- **FR-043**: Der Nutzer MUSS eigene Tipps (Links) in der App einreichen, die offenen Tipps sehen und löschen können; ungültige Links werden abgelehnt.
- **FR-044**: Der Nutzer MUSS in der App Quellen (Subreddits, YouTube-Kanäle, Feeds, X-Accounts und -Suchanfragen), Interessenthemen, Vorlauf, Projekte, Zeitplan, Höchstlängen, Showcase-Plätze, Aktualitätsfenster, Modellzuordnung je Schritt, Stimmen, Sprechweise, Ausgabeordner, Claude-Konto, Zugänge für ElevenLabs, X, Reddit und den Telegram-Bot, die Telegram-Zustellung sowie Limits pflegen können.
- **FR-045**: Das System MUSS Zugangsschlüssel für ElevenLabs, X, Reddit und den Telegram-Bot geschützt für den Windows-Benutzer speichern und DARF sie nicht im Klartext anzeigen oder protokollieren.
- **FR-046**: Das System MUSS alle Folgen samt Audio, Themen und Bewertungen dauerhaft aufbewahren, bis der Nutzer sie löscht; Fundstücke werden nach 90 Tagen gelöscht.

**Verbrauch und Limits**

- **FR-047**: Das System MUSS je Lauf und Schritt sowie je Monat den Claude-Verbrauch (Dauer, Tokens, vom Claude-Prozess gemeldete Kosten) anzeigen, ohne ihn zu begrenzen.
- **FR-048**: Das System MUSS Monatslimits für ElevenLabs-Zeichen (Standard: 56.000) und X-API-Kosten (Standard: 10 $) durchsetzen und DARF sie nicht überschreiten.
- **FR-049**: Das System MUSS warnen, wenn 80 % eines Limits erreicht sind, und informieren, wenn wegen eines Limits eine Quelle nur eingeschränkt abgefragt oder die Ersatzstimme verwendet wird.
- **FR-050**: Das System MUSS einen Lauf, der am Nutzungslimit des Claude-Abos scheitert, pausieren und automatisch fortsetzen, sobald wieder Nutzung möglich ist, und den Nutzer darüber informieren.

**Telegram (optional)**

- **FR-053**: Der Nutzer MUSS einen eigenen Telegram-Bot verbinden können: Bot-Token im geschützten Schlüsselspeicher hinterlegen, dem Bot schreiben und den Chat in der App übernehmen, eine Testnachricht senden und die Verbindung wieder trennen. Name, Beschreibung und Profilbild des Bots MUSS die App selbst setzen, sobald der Token hinterlegt oder der Chat verbunden wird; ein vorhandenes eigenes Profilbild bleibt, Fehler dabei verhindern die Verbindung nicht.
- **FR-054**: Ist Telegram eingeschaltet und ein Chat verbunden, MUSS das System jede fertige Folge an genau diesen Chat schicken, wahlweise als Audio, als Bericht zum Lesen oder beides; bei Flaute nur einen kurzen Hinweis. Ein Fehlschlag beim Senden macht die Folge nicht ungültig, sondern wird zum Hinweis des Laufs.
- **FR-055**: Der Nutzer MUSS eine Folge aus dem Archiv jederzeit erneut an den verbundenen Chat senden können.

**Privatsphäre**

- **FR-051**: Das System DARF KEINE Telemetrie senden und KEINE Inhalte veröffentlichen; Netzwerkzugriffe gehen nur zu den Quellen, den Seiten, die für die Recherche gelesen werden, den eingerichteten Diensten (ElevenLabs, X-API, Telegram-Bot-API), dem Claude-Dienst über den Claude-Prozess und der Update-Quelle.
- **FR-052**: Das System DARF KEINEN von außen erreichbaren Netzwerk-Port öffnen. Ausnahme: Die Avalonia-Hülle
  (macOS) liefert die Oberfläche über einen Server aus, der nur an `127.0.0.1` gebunden ist, einen Zufallsport
  nutzt, nur mit Zugangsschlüssel antwortet und erst beim ersten Zeigen des Fensters startet
  (docs/plan-mac-windows.md › 3.2).

### Key Entities

- **Quelle**: Eine konfigurierte Fundstelle (Subreddit, Kanal, Feed, X-Account, Suchanfrage) mit Typ, Aktiv-Status und Zeitpunkt des letzten Abrufs.
- **Fundstück**: Ein einzelner Beitrag aus einer Quelle mit Link, Text, Zeitpunkt, Kennzahlen zur Aufmerksamkeit und Abrufweg (direkt, Websuche, X-API).
- **Kandidat**: Ein Thema, zu dem ein oder mehrere Fundstücke gehören; trägt Art (Neuigkeit oder Showcase), Bewertung, Herkunft (automatisch oder eigener Tipp) und Status (neu, ausgewählt, verworfen, bereits behandelt).
- **Tipp**: Ein vom Nutzer eingereichter Link mit Status (offen, aufgenommen, abgelehnt mit Grund).
- **Interessenthema**: Ein vordefiniertes oder eigenes Thema mit Gewicht und Aktiv-Status.
- **Bewertung**: Daumen hoch oder runter des Nutzers zu einem Thema einer Folge.
- **Projekt**: Ein eingetragener lokaler Ordner mit Steckbrief (Zweck, Technik, Baustellen), Notizen des Nutzers und Stand der letzten Aktualisierung.
- **Themenbeitrag**: Ein ausgewähltes Thema innerhalb einer Folge mit Zusammenfassung, Vorschaubild, Quellen- und Ressourcenlinks, Kennzeichen (Showcase, Update, eigener Tipp) und optionalem Einsatzvorschlag.
- **Folge**: Ergebnis eines Laufs mit Datum, Themenbeiträgen, Dialogskript, Audio, Ausgabestatus und Hinweisen (ausgefallene Quellen, Ersatzstimme).
- **Lauf**: Eine Ausführung der Pipeline (geplant, nachgeholt oder manuell) mit Schritten, Status, Fehlern, Dauer und Verbrauch je Schritt.
- **Verbrauch und Limit**: Monatslimit je kostenpflichtigem Dienst und der aufgelaufene Verbrauch; Claude-Verbrauch nur erfasst.
- **Einstellungen**: Zeitplan, Höchstlängen, Showcase-Plätze, Aktualitätsfenster, Modellzuordnung, Stimmen, Sprechweise, Ausgabeordner, Telegram-Zustellung, Claude-Konto, Hauptschalter, Autostart, Kassettenansicht (3D oder 2D), Material-Ansicht der Kassette.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: An Terminen, zu denen der Rechner läuft, sind mindestens 95 % der Folgen zum festgelegten Zeitpunkt fertig, gemessen über einen Monat.
- **SC-002**: Ein verpasster Termin ist spätestens 60 Minuten nach dem nächsten Start nachgeholt.
- **SC-003**: Der Nutzer bewertet nach den ersten vier Wochen mindestens 70 % der Themen einer Folge positiv.
- **SC-004**: Kein Thema erscheint innerhalb von 60 Tagen zweimal, ohne als Update gekennzeichnet zu sein.
- **SC-005**: Jede Aussage einer Folge lässt sich über die mitgelieferten Quellenlinks nachprüfen; bei einer Stichprobe von 20 Themen enthält keines eine erfundene Tatsache.
- **SC-006**: Die monatlichen Kosten für Sprachsynthese und X-API bleiben in jedem Monat innerhalb der Limits, ohne dass der Nutzer eingreifen muss.
- **SC-007**: Die Ersteinrichtung (Claude-Konto, Themenauswahl, Quellen wählen, erstes Projekt) dauert höchstens 10 Minuten.
- **SC-008**: Mindestens die Hälfte der Folgen enthält einen Einsatzvorschlag, den der Nutzer als konkret verwertbar einstuft (positive Bewertung des betreffenden Themas).
- **SC-009**: Bei einem Fehlschlag erfährt der Nutzer innerhalb von 15 Minuten nach dem geplanten Zeitpunkt, was fehlt und warum.
- **SC-010**: Ein eingereichter Tipp mit verwertbarem Inhalt erscheint in 100 % der Fälle in der nächsten Folge.
- **SC-011**: In keinem Lauf wird ein Programm aus einer Quelle oder einem Projekt gebaut, installiert oder gestartet, und kein Projektordner wird verändert.
- **SC-012**: Kein Lauf verwendet einen Anthropic-API-Schlüssel; alle Sprachmodell-Aufrufe sind im Lauf-Protokoll dem gewählten Claude-Konto zugeordnet.
- **SC-013**: Während eines Laufs bleibt der Rechner normal bedienbar; die App selbst bleibt reaktionsfähig (Fensterwechsel und Player ohne spürbare Verzögerung).
- **SC-014**: Eine fertige Folge lässt sich innerhalb von 3 Sekunden nach dem Öffnen in der App abspielen.

## Assumptions

- Es gibt genau einen Nutzer auf einem Windows-Rechner; Mehrbenutzerbetrieb, Synchronisierung zwischen Rechnern, ein Podcast-Feed, Veröffentlichung, ein Telegram-Bot mit Befehlen oder für mehrere Chats, Video, macOS und das Ausprobieren von Tools durch Ausführen sind nicht Teil des Umfangs.
- Der Rechner läuft an den meisten Terminen; wenn nicht, genügt das Nachholen beim nächsten Start. Ein Wecken des Rechners aus dem Ruhezustand ist nicht Teil des Umfangs.
- Der Claude-Prozess (Claude Code) ist installiert und mit einem Abo angemeldet; MCACC ist optional und wird nur für die Profilwahl genutzt. Die vom Claude-Prozess gemeldeten Kosten sind ein Richtwert, keine Rechnung.
- Inhalte der eingetragenen Projekte dürfen zur Analyse an den Claude-Dienst übermittelt werden; eingetragen werden nur private Projekte des Nutzers.
- Der Nutzer stellt bei Bedarf ein ElevenLabs-Abo (Standard: 56.000 Zeichen-Credits pro Monat, erneuert sich monatlich) und X-API-Guthaben bereit; ohne beides arbeitet die App mit Ersatzstimme und X nur über die Websuche.
- Bei rund neun Folgen im Monat stehen pro Folge etwa 6.000 Zeichen Sprachsynthese zur Verfügung; die Höchstlängen von etwa 6 Minuten Dialog und etwa 1 Minute Schlussblock folgen daraus.
- „Wesentliche Neuerung“ bei bereits behandelten Themen bedeutet eine neue Version, Veröffentlichung oder inhaltlich neue Information, nicht bloß erneute Aufmerksamkeit.
- Die Warnschwelle von 80 % ist eine Voreinstellung und gilt für beide Limits.
- Der Schlussblock „Für deine Projekte“ wird von einer der beiden Dialogstimmen gesprochen.
- Voreinstellungen (Themenkacheln, Quellenliste, Stimmen, Sprechweise) werden aus Biber-News übernommen; es werden keine Folgen, Bewertungen oder Einstellungen importiert.
- Technische Vorgaben des Nutzers für die Planungsphase (keine Anforderungen dieser Spezifikation): Windows-Desktop-App mit .NET 10, WPF und eingebetteter Web-Oberfläche (WebView2), lokale SQLite-Datenbank, Installer mit Auto-Update aus GitHub Releases (Velopack), öffentliches Repository `BenjaminBiber/Mitschnitt` unter MIT-Lizenz.
