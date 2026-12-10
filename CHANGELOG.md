# Changelog

Alle nennenswerten Änderungen an diesem Projekt stehen in dieser Datei.

Das Format folgt [Keep a Changelog](https://keepachangelog.com/de/1.1.0/),
die Versionsnummern folgen [Semantic Versioning](https://semver.org/lang/de/).

## [Unreleased]

## [1.0.0] - 2026-12-10

Erste vollständige Version: README mit Funktionen, Installation, `claude`-Profil und Datenschutz; Quickstart-Durchlauf V1–V19 dokumentiert.

### Added

- Spec-Kit, Constitution und Spezifikation `001-desktop-app`.
- Repository-Grundgerüst: Solution, zentrale Paketversionen, Build-Einstellungen, `.editorconfig`.
- Repo-Dokumente: `CLAUDE.md`, `README.md`, `LICENSE` (MIT), `SECURITY.md`, `CHANGELOG.md`,
  `THIRD-PARTY-NOTICES.md`.
- CI: `build.yml` (Build, `dotnet test`, `node --test`) und `release.yml` (Velopack-Release, sobald `<Version>`
  auf `main` steigt).
- Auto-Update: `UpdateService` (Velopack, GitHub Releases) und Reiter „Über/Updates“ mit Version, „Nach Updates
  suchen“ und „Installieren und neu starten“; Tray „Nach Updates suchen“ startet die Suche.
