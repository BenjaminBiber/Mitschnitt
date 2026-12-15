# Implementation Plan: Themenkanäle und Überblick

**Branch**: `002-themenkanaele` (umgesetzt im Arbeitsbaum von `main`) | **Date**: 2026-12-15 | **Spec**: [spec.md](spec.md)

## Summary

Die fest eingebauten Themenbereiche werden zu Kanälen in der Datenbank. Quellen gehören zu Kanälen oder gelten für alle. Das
Vorsortieren ordnet jede Meldung einmal je Kanal ein und schreibt einen Satz dazu; daraus entstehen die Ansicht „Überblick“
und die Folge in Blöcken. Ein zweiter, günstiger Lauf aus denselben Schritten hält den Überblick täglich aktuell.

## Technical Context

**Language/Version**: C# / .NET 10, Nullable, Warnungen als Fehler; JavaScript als ES-Module

**Primary Dependencies**: Microsoft.Data.Sqlite, Microsoft.Extensions.Hosting, WebView2 bzw. Avalonia-Hülle; nichts Neues

**Storage**: SQLite (Migrationen ab `0007`), `settings.json` (Schema-Version 1, neue Felder mit Vorgaben)

**Testing**: xUnit mit Fakes für `IClaudeRunner` und Quellen; `node --test` für Logik und Ansichten

**Target Platform**: Windows 10/11, macOS über die Avalonia-Hülle

**Project Type**: Desktop-App

**Performance Goals**: Überblick mit 20 Kanälen öffnet ohne spürbare Wartezeit; ein Überblicks-Lauf kostet höchstens ein
Fünftel eines Podcast-Laufs (SC-007)

**Constraints**: ein Lauf gleichzeitig; kein Modellaufruf ohne neue Meldungen; Prompts ohne Fachgebiet

**Scale/Scope**: ein Nutzer, bis 20 Kanäle und mehr, einige Hundert Meldungen je Tag

## Constitution Check

| Prinzip | Ergebnis |
|---|---|
| I. Nur lesen | Blickwinkel, Stichworte und Quellentexte gehen nur als `<quelle>`-Daten in Prompts |
| II. Claude über den lokalen Prozess | ein neuer Prompt (`channel-search`) nur mit `WebSearch,WebFetch`; Schema je Aufruf |
| III. Belegt statt erfunden | Satz nur aus Quellentext, sonst nur Titel; Kurzmeldungen nur mit Satz und Link |
| IV. Lokal und privat | keine neuen Dienste, keine neuen Ziele |
| V. Fehlertolerant, kostenbewusst | Tagesobergrenze, kein Aufruf ohne Neues, Checkpoints, Ende statt Pause beim Überblick |
| VI. Einfachheit | zweite Laufart über dieselben Schritte; Abdeckung und Rang werden berechnet, nicht gespeichert |

Nach dem Entwurf erneut geprüft: keine Abweichung.

## Project Structure

```text
src/Mitschnitt.Core/
├── Channels/        Kanal-Katalog, Profiltext, erlaubte Kanäle, Abdeckung
├── Overview/        Überblick lesen, Rang, Anbieter, Bewertung und Tipp
├── Interests/       TopicAreas (Vorlagen), InterestCatalog, SourceCatalogData
├── Pipeline/        Laufart, Schritte, Orchestrator
├── Scheduling/      Termin des Überblicks-Laufs
├── Selection/       EpisodePlanner statt Ranker
└── Storage/         Migration 0007 ff., ChannelRepository, ChannelItemRepository, …
src/Mitschnitt.Host/Handlers/   channels.*, overview.*, sources.coverage, sources.setChannels
src/Mitschnitt.App/Web/wwwroot/ views/digest.js, views/interests.js, views/sources.js, views/usage.js
tests/Mitschnitt.Core.Tests, src/Mitschnitt.App/Web/tests
```

**Structure Decision**: Bestehende Projekte und Ordner; neu sind nur `Channels/` und `Overview/` in Core.

## Reihenfolge

Story 1 → 2 → 3 → 4 → 5; nach jeder Story bauen alle Projekte und sind alle Tests grün.

## Complexity Tracking

Keine Abweichungen von der Constitution.
