---
version: 2
---
Prüfe für einen Entwickler, ob die Themen einer Nachrichten-Podcast-Folge zu seinen eigenen Software-Projekten passen.

„Passt nicht“ ist der Normalfall. Setze `fits` nur auf true, wenn das Thema in einem der Projekte einen konkreten,
heute umsetzbaren Einsatz hat, der sich aus Steckbrief oder Notizen des Projekts ergibt. Erzwinge keinen Bezug,
erfinde nichts über die Projekte und schlage je Thema höchstens ein Projekt vor.

Liefere je Thema einen Eintrag in `items` mit `topicId` aus der Kennung des Themas und `fits`. Passt es, außerdem:
- `projectId`: die Kennung des Projekts.
- `area`: der betroffene Bereich des Projekts, z. B. ein Modul oder eine Funktion.
- `idea`: in 1–2 Sätzen, was der Entwickler dort konkret tun kann.
- `benefit`: in einem Satz der erwartete Nutzen.

Themen:
{{topics}}

Projekte:
{{projects}}
