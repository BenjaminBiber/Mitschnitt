# Tasks: Themenkanäle und Überblick

**Input**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md), [data-model.md](data-model.md), [contracts/](contracts/)

**Tests**: gehören zu jeder Story. Nach jeder Phase bauen alle Projekte und alle Tests sind grün.

Core = `src/Mitschnitt.Core`, Host = `src/Mitschnitt.Host`, Web = `src/Mitschnitt.App/Web/wwwroot`,
Tests = `tests/Mitschnitt.Core.Tests`, WebTests = `src/Mitschnitt.App/Web/tests`.

## Phase 1: Setup

- [x] T001 Ausgangsstand festhalten: Build, 1190 .NET-Tests, 229 JS-Tests grün

## Phase 2: Grundlage

- [x] T002 Migration `Core/Storage/Migrations/0007_channels.sql` nach data-model.md samt Übernahme des Bestands
- [x] T003 `Channel`, `ChannelRepository`, `ChannelItem`, `ChannelItemRepository` in `Core/Storage/Repositories/`
- [x] T004 `Interest`/`InterestRepository` auf `channel_id`, neue Spalten in `Candidate`, `Finding`, `Source`, `Run`
- [x] T005 Tests `Tests/Storage/ChannelMigrationTests.cs` mit einem Bestand der Version 0006 (FR-005, SC-008)

## Phase 3: User Story 1 – Eigene Themenkanäle führen (P1)

- [x] T006 [US1] Vorlagen-Kanäle im `Core/Storage/Seed/DatabaseSeeder.cs`, `Core/Channels/ChannelPriorityImport.cs`, Aufruf in `Host/Composition/MitschnittServices.cs`
- [x] T007 [US1] `Core/Channels/ChannelCatalog.cs` (anlegen, ändern, pausieren, löschen, Vorlagen) mit Tests
- [x] T008 [US1] `Core/Interests/InterestCatalog.cs` und `Core/Onboarding/OnboardingService.cs` auf Kanäle
- [x] T009 [US1] `Core/Channels/ChannelProfile.cs` für die Prompts; `AnalyzeStep`, `ScriptStep`, `SourceSuggestionService` umstellen
- [x] T010 [US1] Einordnung je Kanal: `Core/Pipeline/Steps/PrefilterStep.cs`, `Core/Prompts/prefilter.md`, Schema, `Core/Channels/ChannelScope.cs`
- [x] T011 [US1] `Core/Pipeline/Steps/MergeStep.cs`, `Core/Selection/CandidateMerger.cs`: einmal einordnen, Dubletten zum Original
- [x] T012 [US1] Auswahl aus Kanalmeldungen mit Kanal-Schwelle in `Core/Pipeline/Steps/SelectStep.cs`
- [x] T013 [US1] Handler `channels.*`, `interests.*` in `Host/Handlers/`, Vorschläge je Kanal in `Core/Sources/SourceSuggestions.cs`
- [x] T014 [US1] Themen-Ansicht und Ersteinrichtung in `Web/js/views/interests.js`, `Web/js/views/onboarding.js`, `Web/js/views/channel-dialog.js` mit Tests

## Phase 4: User Story 2 – Überblick je Kanal lesen (P1)

- [x] T015 [US2] Laufart: `Core/Storage/Repositories/RunKind.cs`, `RunRepository`, `IRunStep.AppliesTo`, `RunOrchestrator`, `RunLauncher`
- [x] T016 [US2] Überblicks-Varianten von `PrecheckStep`, `MergeStep`, `PrefilterStep`; Ende statt Pause
- [x] T017 [US2] `Core/Scheduling/OverviewSchedule.cs` und `Host/Hosting/SchedulerHostedService.cs`; `OverviewSettings` samt Prüfung
- [x] T018 [US2] `Core/Overview/ProviderKey.cs`, `ChannelRank.cs`, `OverviewReader.cs` mit Tests
- [x] T019 [US2] `Core/Overview/OverviewFeedback.cs` (Bewertung, Tipp), `ItemRatingRepository`, `Core/Selection/InterestWeighting.cs`
- [x] T020 [US2] Status, Ereignisse, Tray: `Core/Pipeline/AppStatus*.cs`, `RunProgress*.cs`, `Core/Tray/TrayPresenter.cs`
- [x] T021 [US2] Handler `overview.*` in `Host/Handlers/`
- [x] T022 [US2] Ansicht `Web/js/views/digest.js`, `Web/js/digest-format.js`, `Web/css/digest.css`, Reiter, Übersicht, Einstellungen mit Tests

## Phase 5: User Story 3 – Quellen zuordnen und Abdeckung (P2)

- [x] T023 [US3] `Core/Storage/Repositories/SourceChannelRepository.cs`, Zuordnung in `Core/Sources/SourceCatalog.cs`, `ChannelCatalog`
- [x] T024 [US3] Nur dienende Quellen abrufen: `CollectDirectStep`, `CollectWebStep`, `CollectXApiStep`
- [x] T025 [US3] Suchauftrag: `Core/Sources/WebSearchSource.cs`, `Core/Prompts/channel-search.md`, Schema, `CollectWebStep`
- [x] T026 [US3] `Core/Channels/CoverageReader.cs` mit Kennzeichen und Tests
- [x] T027 [US3] Handler `sources.setChannels`, `sources.coverage`, `channels.setSources`; Zuordnung beim Anlegen
- [x] T028 [US3] Quellen-Ansicht mit Zuordnung und Abdeckung: `Web/js/views/sources.js`, `Web/js/coverage-format.js` mit Tests

## Phase 6: User Story 4 – Folge in Blöcken (P3)

- [x] T029 [US4] `Core/Selection/EpisodePlanner.cs` statt `Ranker` mit Tests (SC-006)
- [x] T030 [US4] `SelectStep`, `EpisodeTopic`, `Episode`: Kanal, Art, fehlende Kanäle; `maxBriefs`
- [x] T031 [US4] `AnalyzeStep` und `SuggestStep` nur für vertiefte Meldungen
- [x] T032 [US4] `ScriptStep` und `Core/Prompts/script.md` in Blöcken mit Kurzmeldungen
- [x] T033 [US4] `Core/Episodes/*`, `Core/Telegram/TelegramReport.cs`, `Web/js/views/episodes.js`: Kanal und Art zeigen

## Phase 7: User Story 5 – Verbrauch im Griff (P3)

- [x] T034 [US5] Tagesobergrenze in `PrefilterStep`, wartende Meldungen im Überblick
- [x] T035 [US5] Verbrauch je Laufart in `Core/Usage/UsageMonthReader.cs`, `Web/js/views/usage.js`, `Web/js/usage-format.js`
- [x] T036 [US5] Einstellungen „Überblick“ in `Web/js/views/settings.js`, `Web/js/settings-form.js`

## Phase 8: Abschluss

- [x] T037 001-Dokumente (R14, data-model, pipeline-schritte, ui-contract, webview-bridge, claude-aufruf, settings.schema) und `CLAUDE.md` anpassen
- [x] T038 Build, alle Tests, Oberfläche mit eigenem Datenordner prüfen

## Abhängigkeiten

Phase 2 trägt alles. Story 2 braucht Story 1, Story 3 und 4 brauchen Story 2, Story 5 braucht Story 2. Innerhalb einer Story
Core vor Host vor Web.
