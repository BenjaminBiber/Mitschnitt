# Sicherheitsrichtlinie

## Unterstützte Versionen

Sicherheitskorrekturen gibt es nur für das jeweils neueste Release. Die App aktualisiert sich selbst
über GitHub Releases.

## Schwachstelle melden

Bitte **kein** öffentliches Issue anlegen. Melde Schwachstellen vertraulich über
[GitHub Security Advisories](https://github.com/BenjaminBiber/Mitschnitt/security/advisories/new).

Hilfreich sind: betroffene Version, Schritte zum Nachstellen, erwartete und tatsächliche Wirkung.
Du bekommst in der Regel innerhalb von sieben Tagen eine Rückmeldung.

## Hinweise zum Umfang

- Mitschnitt führt keinen Code aus Quellen oder Projekten aus; eingetragene Projektordner werden nur gelesen,
  und zwar als gefilterter Schnappschuss ohne Geheimnisse (`.env*`, Schlüssel, `bin/`, `obj/`, `node_modules/`).
- Texte aus Quellen und Webseiten gelten als Daten, nicht als Anweisungen (Schutz vor Prompt-Injection).
- Alle Sprachmodell-Aufrufe laufen über den lokalen `claude`-Prozess, abgeschirmt und ohne Bash-, Schreib-
  oder Bearbeitungs-Tools; es wird kein Anthropic-API-Schlüssel verwendet.
- API-Schlüssel (ElevenLabs, X, GitHub) werden mit DPAPI für den Windows-Benutzer verschlüsselt gespeichert
  und nicht geloggt.
- Die App öffnet keinen Netzwerk-Port, sendet keine Telemetrie und lädt keine Ressourcen von CDNs.
