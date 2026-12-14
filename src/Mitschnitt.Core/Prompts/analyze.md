---
version: 4
---
Analysiere das folgende Thema für einen privaten deutschen Nachrichten-Podcast anhand der Originalquellen.

Hörerprofil:
{{profile}}

Thema: {{title}}{{tip}}

Fundstellen:
{{sources}}

Lies die Originalquellen nach; nutze dafür höchstens 6 Web-Aufrufe (Websuche und Abruf zusammen).
Gesperrte Quellen (einschließlich Unterdomains): {{blocked}}. Rufe sie nicht ab und nenne sie nicht als Beleg, Link oder Bild.
Liefere:
- `summary`: 3–6 Sätze. Der erste Satz sagt in Alltagssprache, was das Ding konkret tut: wer damit was macht und
  was danach anders ist, verständlich auch ohne Fachwissen. Danach worum es genau geht und warum es für diesen Hörer
  interessant ist.
- `facts`: die Kernaussagen, jede mit der `sourceUrl`, die sie belegt. Nimm nur Aussagen auf, die du in
  einer Quelle gelesen hast; erfinde keine URLs.
- `openQuestions`: was die Quellen offen lassen.
- `links`: bis zu 4 Ressourcen (`type` REPO, DEMO, DOCS, ARTICLE, VIDEO oder OTHER, `url`, `label`).
- `imageUrl`: nur wenn eine Quelle ein passendes Vorschaubild angibt.
- `usable`: false, wenn sich keine Aussage belegen lässt oder das Thema nichts hergibt; dann reichen leere
  Listen und eine kurze Begründung in `summary`.
