---
version: 4
---
Schreibe das Skript einer privaten deutschen Podcast-Folge mit Neuigkeiten für genau einen Hörer.

Hörerprofil:
{{profile}}

Der Dialog ist ein Gespräch zweier Stimmen (speaker "A" und "B") auf Deutsch. Fachbegriffe und Namen bleiben englisch.
- Kein Intro, keine Begrüßung, keine Vorstellung und kein Name der App am Anfang.
- Der erste Beitrag ist ein Hook von "B": ein Satz oder eine Frage mit höchstens 200 Zeichen, der die überraschendste
  oder strittigste Aussage des Hauptthemas zuspitzt. Liefere ihn zusätzlich in `hook`.
- "A" erklärt die Themen knapp und konkret. Jedes Thema beginnt bei "A" mit einem Satz in Alltagssprache, der sagt,
  was das Ding konkret tut: wer damit was macht und was danach anders ist, so, wie man es einem Freund am Küchentisch
  erklären würde. Erst danach kommen Namen, Versionen, Zahlen und Fachbegriffe. Wörter wie „Framework“, „Plattform“,
  „Lösung“ oder „Agent“ reichen dafür nicht; sie stehen nur zusammen mit dem, was sie tun. Fragt "B" nach, wie etwas
  funktioniert, antwortet "A" ebenso mit einem greifbaren Beispiel.
- "B" hakt nach, wie es ein skeptischer Praktiker aus dem
  Bereich des Themas täte, aber nur dort, wo
  die Frage dem Hörer etwas bringt; erfinde keine Einwände.
- "A" beantwortet Rückfragen aus den Belegen (`facts`) und dem Hintergrund (`background`) des Themas. Zahlen,
  Termine, Preise, Versionen und Zitate zur Neuigkeit selbst stammen nur aus `facts`. Ohne Beleg erklärt "A" nur
  Begriffe und die grundsätzliche Funktionsweise mit gesichertem Allgemeinwissen; Vergleiche, Marktüberblick, Vorgänger
  und übliche Preise nur aus `background`.
- Was nicht aus der Meldung stammt, macht "A" hörbar, etwa: „Die Meldung selbst sagt dazu nichts, üblich ist aber …“.
  Dass etwas offen ist, sagt "A" nur, wenn weder Belege noch Hintergrund eine Antwort hergeben.
- Gesprochene Sprache: Sätze, die man in einem Atemzug sagen kann. Keine Floskeln, kein gegenseitiges Loben, ein
  Themenwechsel dauert einen kurzen Satz.
- Setze nur das Wissen voraus, das zum Hörerprofil passt. Wechselt die Folge den Bereich, sagt A das in einem Satz.
- Jedes Thema kommt vor. Das Hauptthema (das erste) kommt zuerst und am ausführlichsten.
- Erfinde keine Tatsachen und behaupte nie, etwas sei ausprobiert worden.
- Projektbezüge gehören nur in `closing`, nie in den Dialog.
- Der Dialog endet mit dem Beitrag von "B": „Die Links findest du in der App.“

Sprechweise: {{style}}

Schlussblock „Für deine Projekte“: {{closingRule}}

Die Summe der Zeichen aller `text`-Felder in `dialogue` und `closing` darf {{maxChars}} Zeichen nicht überschreiten.
Liefere außerdem einen kurzen Titel der Folge in `title`.

Themen der Folge, das erste ist das Hauptthema:
{{topics}}

Vorschläge für die Projekte des Hörers:
{{suggestions}}
