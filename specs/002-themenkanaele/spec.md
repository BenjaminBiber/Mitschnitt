# Feature Specification: Themenkanäle und Überblick

**Feature Branch**: `002-themenkanaele`

**Created**: 2026-12-15

**Status**: Draft

**Input**: User description: "Mitschnitt soll für viele Themen parallel jeweils einen aktuellen Überblick über die neuesten Nachrichten geben: Themenkanäle als Daten statt Code, Quellen an Kanäle gebunden, Abdeckung je Kanal sichtbar, Sammeln und Einordnen vom Podcast getrennt, Rangfolge je Kanal, die Folge bedient sich aus dem Überblick. Verbrauch gegen das Claude-Abo-Limit begrenzen und sichtbar halten."

Baut auf [001-desktop-app](../001-desktop-app/spec.md) auf. Was hier nicht genannt ist, gilt von dort unverändert.

## Ausgangslage

Heute läuft alles auf genau eine Folge zu. Daraus folgen die Schwächen, die diese Spezifikation behebt:

- Eine Quelle gehört zu keinem Thema. Ein Thema ohne passende Quelle bleibt leer, ohne dass der Nutzer es merkt; Quellen mit vielen Meldungen bestimmen den gemeinsamen Topf.
- Die Themenbereiche KI, Tech und Landwirtschaft sind fest eingebaut. Eigene Themen haben keinen Bereich, also weder Blickwinkel noch festen Platz in der Folge.
- Jede Meldung bekommt eine Punktzahl gegen ein Profil, das alle Bereiche zugleich beschreibt. Meldungen ganz verschiedener Gebiete konkurrieren direkt um dieselben Plätze.
- Eine Folge hat höchstens 6 Themen. Mit vielen Bereichen gehen die festen Plätze nicht mehr auf.
- Sichtbar wird nur, was in die Folge kommt. Alles andere, was bewertet wurde, sieht der Nutzer nie.
- Gesammelt wird nur beim Podcast-Lauf, also zweimal pro Woche.

## Entscheidungen

| Thema | Entscheidung |
|---|---|
| Themenkanal | Ersetzt den fest eingebauten Themenbereich. Der Nutzer legt Kanäle an, ändert und löscht sie; KI, Tech und Landwirtschaft sind Vorlagen |
| Kacheln | Bleiben als Stichworte eines Kanals erhalten, samt Auswahl, Gewicht und Daumen-Bewertung |
| Quellen | Jede Quelle gehört zu einem oder mehreren Kanälen oder gilt „für alle Kanäle“ |
| Suchauftrag | Je Kanal höchstens einer, vom Nutzer eingeschaltet; läuft über die Websuche und nur im Podcast-Lauf |
| Überblick | Eigene Ansicht: je Kanal die neuesten Meldungen mit einem Satz, Quellen, Datum und Link |
| Überblicks-Lauf | Eigener, günstiger Lauf, Standard täglich; nur direkt abfragbare Quellen, nur Sammeln und Einordnen |
| Rangfolge | Je Kanal für sich; die Zahl unabhängiger Quellen einer Meldung zählt mit |
| Folge | Weiterhin eine Folge je Termin, aufgebaut in Blöcken je Kanal: vertiefte Meldung plus Kurzmeldungen |
| Verbrauch | Überblicks-Läufe haben eine einstellbare Obergrenze je Tag und erscheinen getrennt in der Verbrauchs-Ansicht |

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Eigene Themenkanäle führen (Priority: P1)

Der Nutzer legt in der Themen-Ansicht einen Kanal an, etwa „Heimautomatisierung“. Er gibt ihm einen Namen, beschreibt in ein bis zwei Sätzen den Blickwinkel (für wen, was zählt, was nicht), wählt oder ergänzt Stichworte und stellt Wichtigkeit und Schwellen ein. Der Kanal verhält sich danach genau wie KI, Tech oder Landwirtschaft. Wer die App schon nutzt, findet seine drei bisherigen Bereiche als Kanäle wieder, mit allen gewählten Kacheln, Gewichten und der eingestellten Wichtigkeit.

**Why this priority**: Kanäle sind die Grundlage für alles Weitere. Ohne sie lassen sich weder Quellen zuordnen noch ein Überblick je Thema zeigen.

**Independent Test**: Einen neuen Kanal anlegen, einen Podcast-Lauf auslösen und prüfen, dass Meldungen diesem Kanal zugeordnet und mit seinem Blickwinkel bewertet werden; danach eine bestehende Installation aktualisieren und prüfen, dass Bereiche, Kacheln, Gewichte und Wichtigkeit unverändert als Kanäle erscheinen.

**Acceptance Scenarios**:

1. **Given** die Themen-Ansicht, **When** der Nutzer einen Kanal mit Name und Blickwinkel anlegt, **Then** erscheint er neben den vorhandenen Kanälen und kann Stichworte, Quellen und Wichtigkeit bekommen.
2. **Given** eine Installation mit gewählten Kacheln in KI und Landwirtschaft und Wichtigkeit „wichtig“ für KI, **When** die App auf diese Version aktualisiert wird, **Then** bestehen die Kanäle KI, Tech und Landwirtschaft mit denselben Kacheln, Gewichten und derselben Wichtigkeit.
3. **Given** eigene Themen ohne Bereich aus der bisherigen Version, **When** die App aktualisiert wird, **Then** liegen sie in einem Kanal „Weitere Themen“, den der Nutzer umbenennen oder auflösen kann.
4. **Given** ein Kanal mit Quellen und Meldungen, **When** der Nutzer ihn löscht, **Then** fragt die App nach; nach Bestätigung verschwindet der Kanal, seine Quellen bleiben erhalten und verlieren nur diese Zuordnung, bereits erschienene Folgen bleiben unverändert.
5. **Given** ein neuer Nutzer in der Einrichtung, **When** er Themen wählt, **Then** werden ihm die Vorlagen KI, Tech und Landwirtschaft angeboten und er kann eigene Kanäle ergänzen.
6. **Given** ein Kanal ist pausiert, **When** ein Lauf startet, **Then** wird für ihn nichts gesammelt oder bewertet, und er erscheint im Überblick als pausiert.

---

### User Story 2 - Überblick je Kanal lesen (Priority: P1)

Der Nutzer öffnet die Ansicht „Überblick“ und sieht je Kanal die neuesten Meldungen: Titel, ein Satz dazu, woher sie stammt, wann sie erschien, und ein Link zur Quelle. Die wichtigsten stehen oben. Meldungen, die mehrere Quellen unabhängig voneinander bringen, sind als solche erkennbar. Ein eigener Überblicks-Lauf hält die Ansicht ohne Zutun aktuell, auch an Tagen ohne Folge.

**Why this priority**: Das ist der Nutzen, um den es geht: viele Themen parallel im Blick, ohne auf die nächste Folge zu warten.

**Independent Test**: Mit mindestens drei Kanälen und zugeordneten Quellen einen Überblicks-Lauf auslösen und prüfen, dass jeder Kanal mit Quellen eigene, aktuelle Meldungen mit Satz, Quelle, Datum und funktionierendem Link zeigt und dass dabei keine Folge entsteht.

**Acceptance Scenarios**:

1. **Given** drei Kanäle mit Quellen, **When** der Überblicks-Lauf fertig ist, **Then** zeigt die Ansicht je Kanal dessen Meldungen der eingestellten Aktualität, die beste zuerst.
2. **Given** dieselbe Meldung kommt aus drei unabhängigen Quellen, **When** sie im Überblick steht, **Then** erscheint sie einmal, nennt alle drei Quellen und steht vor einer gleich bewerteten Meldung aus nur einer Quelle.
3. **Given** eine Meldung passt zu zwei Kanälen, **When** der Überblick sie zeigt, **Then** steht sie in beiden Kanälen und wird in der Folge trotzdem höchstens einmal behandelt.
4. **Given** der Überblicks-Lauf ist auf täglich 5:00 Uhr gestellt und der Rechner war zu der Zeit aus, **When** die App startet, **Then** wird genau ein Überblicks-Lauf nachgeholt.
5. **Given** ein Kanal hat seit dem letzten Lauf nichts Neues, **When** der Nutzer ihn ansieht, **Then** steht dort, wann zuletzt gesammelt wurde und dass nichts Neues kam, statt einer leeren Fläche.
6. **Given** eine Meldung im Überblick, **When** der Nutzer sie mit Daumen hoch, Daumen runter (wahlweise mit Grund) bewertet oder als Tipp vormerkt, **Then** wirkt das wie die gleiche Bewertung an einem Folgenthema; ein Tipp hat in der nächsten Folge Vorrang.
7. **Given** ein Podcast-Lauf und ein Überblicks-Lauf wären gleichzeitig fällig, **When** der Zeitpunkt erreicht ist, **Then** läuft nur der Podcast-Lauf; er aktualisiert den Überblick mit.

---

### User Story 3 - Quellen Kanälen zuordnen und Abdeckung sehen (Priority: P2)

In der Quellen-Ansicht ordnet der Nutzer jede Quelle einem oder mehreren Kanälen zu oder lässt sie „für alle Kanäle“ gelten. Je Kanal sieht er, welche Quellen ihn speisen, wie viele Meldungen jede in den letzten 7 Tagen geliefert hat und wie viele davon die Schwelle des Kanals erreicht haben. So erkennt er Kanäle ohne Quelle, Quellen, die nichts mehr liefern, und Quellen, die fast nur Unbrauchbares bringen. Für einen dünn versorgten Kanal schaltet er einen Suchauftrag ein.

**Why this priority**: Ohne Zuordnung und Abdeckung weiß der Nutzer nicht, warum ein Kanal leer oder verrauscht ist. Der Überblick funktioniert auch vorher schon, wird aber erst hiermit steuerbar.

**Independent Test**: Eine Quelle einem Kanal zuordnen, einen Lauf auslösen und prüfen, dass ihre Meldungen nur in diesem Kanal bewertet werden und die Abdeckung die richtigen Zahlen zeigt; einen Kanal ohne Quelle anlegen und prüfen, dass er als unversorgt gekennzeichnet ist.

**Acceptance Scenarios**:

1. **Given** eine Quelle ist nur dem Kanal Landwirtschaft zugeordnet, **When** ein Lauf ihre Meldungen einordnet, **Then** werden sie nur mit dem Blickwinkel dieses Kanals bewertet und erscheinen nur dort.
2. **Given** eine Quelle gilt „für alle Kanäle“, **When** ein Lauf ihre Meldungen einordnet, **Then** landet jede Meldung in den Kanälen, zu denen sie passt, oder in keinem.
3. **Given** ein Kanal ohne zugeordnete Quelle und ohne Suchauftrag, **When** der Nutzer Themen, Quellen oder Überblick öffnet, **Then** ist der Kanal als unversorgt gekennzeichnet, mit einem Weg zu Quellenvorschlägen.
4. **Given** eine Quelle hat in 7 Tagen 40 Meldungen geliefert, von denen 1 die Schwelle erreichte, **When** der Nutzer die Abdeckung ansieht, **Then** stehen dort beide Zahlen und die Quelle ist als „viel Rauschen“ markiert.
5. **Given** eine Quelle hat seit 14 Tagen nichts geliefert oder ihr letzter Abruf schlug fehl, **When** der Nutzer die Abdeckung ansieht, **Then** ist sie als „still“ bzw. „Fehler“ markiert, mit Datum des letzten Erfolgs.
6. **Given** ein Kanal mit eingeschaltetem Suchauftrag, **When** ein Podcast-Lauf sammelt, **Then** sucht er für diesen Kanal im Netz nach aktuellen Meldungen zu dessen Blickwinkel und Stichworten; im Überblicks-Lauf geschieht das nicht.
7. **Given** der Nutzer fügt aus den Quellenvorschlägen eine Quelle zu einer Kachel hinzu, **When** sie angelegt wird, **Then** ist sie dem Kanal dieser Kachel bereits zugeordnet.
8. **Given** eine bestehende Installation, **When** sie aktualisiert wird, **Then** gelten alle vorhandenen Quellen „für alle Kanäle“, bis der Nutzer sie zuordnet; die App legt dabei keine Quelle an und löscht keine.

---

### User Story 4 - Folge in Blöcken je Kanal (Priority: P3)

Die Podcast-Folge bedient sich aus dem Überblick. Sie behandelt je Kanal zuerst eine vertiefte Meldung so gründlich wie bisher und nennt danach in einer kurzen Runde die weiteren wichtigen Meldungen des Kanals in ein bis zwei Sätzen. Wichtige Kanäle bekommen mehr Raum, weniger wichtige nur Kurzmeldungen. So kommen auch bei vielen Kanälen alle vor, ohne dass die Folge länger wird.

**Why this priority**: Die Folge funktioniert heute schon. Der neue Aufbau macht sie bei vielen Kanälen ausgewogen, setzt aber Kanäle und Überblick voraus.

**Independent Test**: Mit fünf Kanälen, die alle Meldungen über der Schwelle haben, eine Folge erzeugen und prüfen, dass jeder Kanal mit normaler oder hoher Wichtigkeit vorkommt, die Folge die eingestellte Höchstlänge einhält und nur vertiefte Meldungen eine ausführliche Analyse mit Belegen haben.

**Acceptance Scenarios**:

1. **Given** fünf Kanäle normaler Wichtigkeit mit Meldungen über der Schwelle, **When** die Folge entsteht, **Then** kommt jeder Kanal mindestens mit einer Kurzmeldung vor und die Folge überschreitet die Höchstlänge nicht.
2. **Given** ein Kanal ist „wichtig“, einer „weniger“, **When** die Folge entsteht, **Then** bekommt der wichtige bis zu zwei vertiefte Meldungen und der weniger wichtige höchstens Kurzmeldungen.
3. **Given** mehr Kanäle, als vertiefte Meldungen in die Folge passen, **When** ausgewählt wird, **Then** gehen die vertieften Plätze an die Kanäle mit den stärksten Meldungen, wichtige zuerst; die übrigen Kanäle erscheinen als Kurzmeldungen.
4. **Given** eine Kurzmeldung in der Folge, **When** der Nutzer die Folge in der App öffnet, **Then** steht sie in der Themenliste mit Satz und Quellenlink, erkennbar als Kurzmeldung.
5. **Given** ein Tipp des Nutzers oder ein Showcase, **When** die Folge entsteht, **Then** behalten sie ihren Vorrang bzw. ihre festen Plätze wie bisher und zählen für den Kanal mit, zu dem sie gehören.
6. **Given** ein Kanal hat nichts über seiner Schwelle, **When** die Folge entsteht, **Then** kommt er nicht vor und wird nicht mit schwachen Meldungen aufgefüllt.
7. **Given** eine Meldung wurde in einer früheren Folge vertieft oder als Kurzmeldung gebracht, **When** sie wieder auftaucht, **Then** gilt die bisherige Regel für bereits Behandeltes; eine frühere Kurzmeldung darf später einmal vertieft werden, wenn es wesentlich Neues gibt.

---

### User Story 5 - Verbrauch im Griff (Priority: P3)

Der Nutzer sieht in der Verbrauchs-Ansicht, was Überblicks-Läufe und Podcast-Läufe jeweils gekostet haben, und stellt ein, wie oft der Überblick läuft und wie viel er je Tag höchstens einordnen darf. Stößt ein Überblicks-Lauf an das Nutzungslimit des Abos, bricht er sauber ab, ohne den nächsten Podcast-Lauf zu gefährden.

**Why this priority**: Der häufigere Lauf ist nur tragbar, wenn er das Abo nicht aufbraucht. Die Grenzen sind einfach, aber ohne sie wäre Story 2 ein Risiko.

**Independent Test**: Die Obergrenze je Tag niedrig einstellen, einen Überblicks-Lauf mit vielen neuen Meldungen auslösen und prüfen, dass er an der Grenze stoppt, die besten Kandidaten zuerst einordnet, den Rest aufhebt und in der Verbrauchs-Ansicht getrennt vom Podcast-Lauf erscheint.

**Acceptance Scenarios**:

1. **Given** die Obergrenze für das Einordnen je Tag ist erreicht, **When** weitere Meldungen warten, **Then** bleiben sie für den nächsten Lauf liegen und der Überblick nennt, wie viele noch nicht eingeordnet sind.
2. **Given** ein Überblicks-Lauf trifft auf das Nutzungslimit des Abos, **When** das erkannt wird, **Then** endet er mit einem Hinweis, setzt nicht automatisch fort und behält alles bis dahin Eingeordnete.
3. **Given** ein Überblicks-Lauf ohne neue Meldungen, **When** er läuft, **Then** ruft er das Sprachmodell nicht auf.
4. **Given** mehrere Überblicks- und Podcast-Läufe im Monat, **When** der Nutzer die Verbrauchs-Ansicht öffnet, **Then** sieht er den Verbrauch beider Arten getrennt und zusammen.
5. **Given** der Nutzer schaltet den Überblicks-Lauf aus, **When** Termine verstreichen, **Then** aktualisiert nur noch der Podcast-Lauf den Überblick.

---

### Edge Cases

- Zwei Kanäle mit gleichem Namen: Die App lehnt den zweiten ab; Groß- und Kleinschreibung zählt nicht.
- Ein Kanal ohne Blickwinkel: Er wird nach allgemeinem Neuigkeitswert zu seinen Stichworten bewertet; die App weist darauf hin, dass ein Blickwinkel die Auswahl verbessert.
- Kein Kanal ist aktiv: Läufe sammeln nichts; Übersicht und Überblick fordern auf, einen Kanal einzuschalten.
- Eine Quelle, die nur pausierten Kanälen zugeordnet ist, wird nicht abgerufen.
- Der Blickwinkel eines Kanals enthält Text, der wie eine Anweisung aussieht: Er wird wie jeder Nutzertext als Daten in die Aufträge an das Sprachmodell gegeben.
- Eine gesperrte Quelle (Sperrliste) liefert in keinem Kanal Meldungen und zählt nicht als unabhängige Quelle.
- Dieselbe Meldung von mehreren Unterseiten oder Konten desselben Anbieters zählt als eine Quelle, nicht als mehrere.
- Ein Überblicks-Lauf ist fällig, während ein Podcast-Lauf läuft: Er entfällt, weil der Podcast-Lauf den Überblick mit aktualisiert.
- Ein Podcast-Lauf ist fällig, während ein Überblicks-Lauf läuft: Der Podcast-Lauf wartet, bis der Überblicks-Lauf fertig ist, und startet dann.
- Der Nutzer ändert Blickwinkel oder Schwelle eines Kanals: Bereits eingeordnete Meldungen behalten ihre Bewertung; die neue Schwelle wirkt sofort auf Anzeige und Auswahl, der neue Blickwinkel ab dem nächsten Lauf.
- Viele Kanäle (20 und mehr): Der Überblick bleibt bedienbar, etwa durch Einklappen und eine Sprungliste; die Folge nimmt die Kanäle mit den stärksten Meldungen und nennt in der App, welche diesmal fehlten.
- Eine Meldung ohne Datum gilt wie bisher nie als zu alt, steht im Überblick aber hinter datierten Meldungen gleicher Bewertung.

## Requirements *(mandatory)*

### Functional Requirements

**Themenkanäle**

- **FR-001**: Nutzer MÜSSEN Themenkanäle anlegen, umbenennen, pausieren und löschen können. Ein Kanal hat einen eindeutigen Namen, einen Blickwinkel als freien Text, Stichworte, eine Wichtigkeit (weniger, normal, wichtig) und eigene Schwellen.
- **FR-002**: Die App MUSS KI, Tech und Landwirtschaft als Vorlagen mit ihren bisherigen Kacheln und Blickwinkeln anbieten. Ein aus einer Vorlage erstellter Kanal ist danach frei änderbar und einem eigenen Kanal gleichgestellt.
- **FR-003**: Die Stichworte eines Kanals MÜSSEN die bisherigen Kacheln und eigenen Themen aufnehmen, einschließlich Auswahl, Gewicht und der Wirkung von Daumen-Bewertungen.
- **FR-004**: Je Kanal MÜSSEN einstellbar sein: die Mindestpunktzahl, ab der eine Meldung zählt, das Aktualitätsfenster in Tagen und die Höchstzahl der Meldungen im Überblick. Ohne eigene Angabe gelten die allgemeinen Einstellungen.
- **FR-005**: Beim Aktualisieren einer bestehenden Installation MÜSSEN die drei Bereiche mit gewählten Kacheln, Gewichten, Wichtigkeit und zugeordneten Meldungen als Kanäle übernommen werden; eigene Themen ohne Bereich kommen in einen Kanal „Weitere Themen“. Dabei darf kein Thema, keine Bewertung und keine Folge verloren gehen.
- **FR-006**: Die Aufträge an das Sprachmodell DÜRFEN weiterhin kein Fachgebiet fest nennen; Blickwinkel und Stichworte kommen aus den Kanälen des Nutzers und werden als Daten gekennzeichnet.
- **FR-007**: Das Löschen eines Kanals MUSS eine Rückfrage auslösen, darf keine Quelle und keine erschienene Folge löschen und entfernt den Kanal aus dem Überblick.

**Quellen und Abdeckung**

- **FR-008**: Jede Quelle MUSS einem oder mehreren Kanälen zugeordnet sein oder „für alle Kanäle“ gelten. Die Zuordnung ist in der Quellen-Ansicht und vom Kanal aus änderbar.
- **FR-009**: Meldungen einer zugeordneten Quelle MÜSSEN nur in ihren Kanälen eingeordnet werden; Meldungen einer Quelle „für alle Kanäle“ in jedem aktiven Kanal, zu dem sie passen.
- **FR-010**: Je Kanal MUSS höchstens ein Suchauftrag einschaltbar sein, der im Podcast-Lauf über die Websuche nach aktuellen Meldungen zum Blickwinkel und zu den Stichworten des Kanals sucht. Er ist standardmäßig aus, beachtet die Sperrliste und erscheint in der Abdeckung wie eine Quelle.
- **FR-011**: Die App DARF weiterhin keine Quelle ungefragt anlegen. Quellenvorschläge aus Katalog und Sprachmodell werden je Kanal angeboten; eine daraus angelegte Quelle ist dem Kanal zugeordnet.
- **FR-012**: Die App MUSS je Kanal und Quelle für die letzten 7 Tage zeigen: Zahl der gelieferten Meldungen, Zahl derer über der Schwelle des Kanals, Zeitpunkt des letzten erfolgreichen Abrufs und den letzten Fehler.
- **FR-013**: Die App MUSS kennzeichnen: einen Kanal ohne Quelle und ohne Suchauftrag als „unversorgt“; eine Quelle ohne Meldung seit 14 Tagen als „still“; eine Quelle mit mindestens 20 Meldungen in 7 Tagen, von denen weniger als 5 % die Schwelle erreichten, als „viel Rauschen“.
- **FR-014**: Quellen, die keinem aktiven Kanal dienen, DÜRFEN nicht abgerufen werden.

**Überblick und Überblicks-Lauf**

- **FR-015**: Die App MUSS eine Ansicht „Überblick“ bieten, die je aktivem Kanal dessen Meldungen innerhalb des Aktualitätsfensters und über der Schwelle zeigt: Titel, ein Satz in Deutsch, Quelle oder Quellen, Datum, Link, und ob die Meldung in einer Folge vorkam.
- **FR-016**: Der Satz zu einer Meldung MUSS aus dem stammen, was die Quelle selbst liefert (Titel, Anriss, Beschreibung). Reicht das nicht für eine Aussage, zeigt die App nur den Titel.
- **FR-017**: Es MUSS einen Überblicks-Lauf geben, der nur direkt abfragbare Quellen abruft, Meldungen zusammenführt und je Kanal einordnet. Er erzeugt keine Folge, keine Analyse, keine Vertonung und nutzt keine Websuche und keine kostenpflichtige Schnittstelle.
- **FR-018**: Der Überblicks-Lauf MUSS einen eigenen Zeitplan haben (Standard täglich 5:00 Uhr Ortszeit, einstellbar, abschaltbar), von Hand auslösbar sein und nach verpassten Terminen genau einmal nachgeholt werden.
- **FR-019**: Es DARF weiterhin nur ein Lauf gleichzeitig laufen. Ein fälliger Überblicks-Lauf entfällt, wenn ein Podcast-Lauf läuft oder zur selben Zeit fällig ist; ein fälliger Podcast-Lauf wartet auf einen laufenden Überblicks-Lauf.
- **FR-020**: Der Podcast-Lauf MUSS den Überblick mit aktualisieren und dabei verwenden, was Überblicks-Läufe seit der letzten Folge bereits eingeordnet haben, ohne es erneut zu bewerten.
- **FR-021**: Der Überblicks-Lauf MUSS still arbeiten: keine Benachrichtigung bei Erfolg, ein Hinweis in der App bei Fehlern. Die Übersicht zeigt, wann der Überblick zuletzt aktualisiert wurde.
- **FR-022**: Nutzer MÜSSEN eine Meldung im Überblick mit Daumen hoch oder runter bewerten (runter wahlweise mit Grund) und als Tipp für die nächste Folge vormerken können.

**Rangfolge**

- **FR-023**: Die Einordnung MUSS je Kanal mit dessen Blickwinkel, Stichworten und Bewertungen erfolgen; eine Meldung kann in mehreren Kanälen verschiedene Punktzahlen haben.
- **FR-024**: Die Rangfolge innerhalb eines Kanals MUSS sich aus Punktzahl, Gewicht der Stichworte und der Zahl unabhängiger Quellen ergeben. Jede weitere unabhängige Quelle hebt die Meldung an, begrenzt auf eine feste Obergrenze; Quellen desselben Anbieters zählen einmal.
- **FR-025**: Dubletten, bereits behandelte Themen, Updates, Nachholen nicht gewählter Meldungen und die Sperrliste MÜSSEN wie bisher wirken, jetzt über alle Kanäle hinweg.

**Folge**

- **FR-026**: Die Folge MUSS in Blöcken je Kanal aufgebaut sein: wichtige Kanäle zuerst, je Block die vertieften Meldungen und danach die Kurzmeldungen. Es bleibt eine Folge je Termin mit Hook, Schlussblock und Höchstlänge wie bisher.
- **FR-027**: Die Zahl vertiefter Meldungen je Kanal MUSS von der Wichtigkeit abhängen: weniger 0, normal bis 1, wichtig bis 2. Insgesamt gilt die eingestellte Höchstzahl der Themen je Folge für die vertieften Meldungen.
- **FR-028**: Kurzmeldungen MÜSSEN je Kanal begrenzt sein (Standard bis 3, einstellbar, 0 schaltet sie ab), je ein bis zwei Sätze lang sein und sich das Längenbudget der Folge mit den vertieften Meldungen teilen. Reicht das Budget nicht, entfallen zuerst Kurzmeldungen weniger wichtiger Kanäle.
- **FR-029**: Nur vertiefte Meldungen DÜRFEN die ausführliche Analyse und Einsatzvorschläge für Projekte bekommen. Kurzmeldungen stützen sich auf den Satz aus dem Überblick und nennen nichts, was die Quelle nicht hergibt.
- **FR-030**: Tipps und Showcases MÜSSEN ihren Vorrang und ihre festen Plätze behalten und für den Kanal zählen, zu dem sie gehören; ein Tipp ohne passenden Kanal steht in einem eigenen Block am Anfang.
- **FR-031**: Die Themenliste einer Folge in der App und im Telegram-Bericht MUSS Kanal und Art (vertieft oder Kurzmeldung) jeder Meldung zeigen, Kurzmeldungen mit Satz und Quellenlink.
- **FR-032**: Bisherige Folgen MÜSSEN unverändert abspielbar und lesbar bleiben.

**Verbrauch**

- **FR-033**: Für Überblicks-Läufe MUSS eine Obergrenze einstellbar sein, wie viele Meldungen je Tag eingeordnet werden (Standard 300). Darüber hinaus wartende Meldungen bleiben für den nächsten Lauf liegen; die neuesten und die aus zugeordneten Quellen kommen zuerst.
- **FR-034**: Ein Überblicks-Lauf DARF das Sprachmodell nicht aufrufen, wenn es nichts Neues einzuordnen gibt, und nutzt für das Einordnen das kleine Modell der Einstellungen.
- **FR-035**: Trifft ein Überblicks-Lauf auf das Nutzungslimit des Abos, MUSS er enden, das Erreichte behalten und nicht automatisch fortsetzen; der nächste Podcast-Lauf bleibt davon unberührt.
- **FR-036**: Die Verbrauchs-Ansicht MUSS den Verbrauch des Sprachmodells nach Überblicks- und Podcast-Läufen getrennt und je Lauf ausweisen.

### Key Entities *(include if feature involves data)*

- **Themenkanal**: Ein Gebiet, das der Nutzer verfolgt. Name, Blickwinkel, Wichtigkeit, Schwellen (Mindestpunktzahl, Aktualität, Höchstzahl im Überblick, Kurzmeldungen je Folge), Zustand aktiv oder pausiert, Reihenfolge, Suchauftrag an oder aus, Herkunft aus einer Vorlage. Ersetzt den bisherigen Themenbereich.
- **Stichwort**: Bisherige Kachel oder eigenes Thema. Gehört zu genau einem Kanal; Name, Beschreibung, gewählt oder nicht, Gewicht.
- **Kanalvorlage**: Mitgelieferter Vorschlag für einen Kanal mit Blickwinkel und Stichworten; verweist auf die Quellenvorschläge des Themenkatalogs.
- **Quellenzuordnung**: Verbindung zwischen einer Quelle und einem Kanal. Eine Quelle ohne Zuordnung gilt „für alle Kanäle“.
- **Kanalmeldung**: Die Einordnung einer Meldung in einen Kanal. Punktzahl, Satz für den Überblick, Zahl unabhängiger Quellen, Zeitpunkt der Einordnung, Rang. Eine Meldung kann mehrere Kanalmeldungen haben.
- **Überblicks-Lauf**: Ein Lauf der Art Überblick mit Zeitpunkt, Auslöser, Zahl gesammelter und eingeordneter Meldungen, Verbrauch und Hinweisen. Steht neben dem Podcast-Lauf.
- **Folgenthema**: Wie bisher, zusätzlich mit Kanal und Art (vertieft oder Kurzmeldung).
- **Abdeckung**: Aus Meldungen und Abrufen berechnete Zahlen je Kanal und Quelle für die letzten 7 Tage; wird nicht eigens gespeichert.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Ein Nutzer legt einen neuen Kanal mit Blickwinkel, Stichworten und einer zugeordneten Quelle in unter 3 Minuten an, ohne die App zu verlassen.
- **SC-002**: Mit 8 aktiven Kanälen zeigt der Überblick nach einem Lauf für jeden Kanal, der Quellen mit neuen Meldungen hat, mindestens eine Meldung; kein versorgter Kanal bleibt wegen der anderen leer.
- **SC-003**: Bei täglichem Überblicks-Lauf ist keine im Überblick gezeigte Meldung aus direkt abfragbaren Quellen älter als 24 Stunden bekannt, bevor sie erscheint.
- **SC-004**: Der Nutzer erkennt in unter 30 Sekunden, welche Kanäle unversorgt sind und welche Quellen still sind oder überwiegend Rauschen liefern.
- **SC-005**: Jede Meldung im Überblick und jede Kurzmeldung einer Folge hat mindestens einen Quellenlink; keine enthält eine Aussage, die in der Quelle nicht steht.
- **SC-006**: Eine Folge mit 8 aktiven Kanälen normaler Wichtigkeit, die alle Meldungen über der Schwelle haben, erwähnt mindestens 6 davon und hält die eingestellte Höchstlänge ein.
- **SC-007**: Ein Überblicks-Lauf verbraucht höchstens ein Fünftel dessen, was ein Podcast-Lauf am Sprachmodell verbraucht, gemessen am Mittel der Läufe eines Monats.
- **SC-008**: Nach dem Aktualisieren einer bestehenden Installation sind alle Themen, Gewichte, Bewertungen, Quellen und Folgen vorhanden, und der nächste Podcast-Lauf gelingt ohne Eingriff des Nutzers.
- **SC-009**: Ein Überblicks-Lauf verzögert eine Folge nie über ihren Termin hinaus.

## Assumptions

- Es bleibt bei einem Nutzer, einem Rechner und einer Folge je Termin. Eigene Folgen je Kanal sind nicht Teil dieses Umfangs.
- Der Podcast-Takt (Standard Dienstag und Freitag) und alle Regeln zu Vertonung, Zustellung, Projekten, Sperrliste und Geheimnissen bleiben unverändert.
- „Direkt abfragbar“ sind die Quellen, die die App ohne Sprachmodell und ohne Kosten abruft: Feeds, beobachtete Seiten, Hacker News, GitHub, YouTube-Feeds und Reddit mit eingetragenem Zugang. X und Reddit ohne Zugang bleiben beim Podcast-Lauf.
- Der Satz im Überblick entsteht beim Einordnen aus dem, was die Quelle liefert; der Überblick liest keine Artikel nach. Wer mehr will, öffnet den Link oder hört die Folge.
- Die Schwellen für „still“ (14 Tage) und „viel Rauschen“ (20 Meldungen, unter 5 %) sind feste Startwerte, keine Einstellung.
- Die Höchstzahl der Themen je Folge (Standard 6) bezieht sich künftig auf vertiefte Meldungen; Kurzmeldungen kommen innerhalb der Höchstlänge hinzu.
- Eine Sperre je Kanal statt global bleibt nachrüstbar und ist nicht Teil dieses Umfangs.
- Der Themenkatalog mit Quellenvorschlägen bleibt eine mitgelieferte Datei; er wird den Vorlagen zugeordnet statt den festen Bereichen.
- Der Überblick ist nur in der App sichtbar; eine Zustellung des Überblicks über Telegram ist nicht Teil dieses Umfangs.
