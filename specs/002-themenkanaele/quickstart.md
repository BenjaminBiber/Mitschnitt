# Quickstart: Prüfszenarien Themenkanäle

```powershell
dotnet build Mitschnitt.slnx -c Debug
dotnet test Mitschnitt.slnx
node --test "src/Mitschnitt.App/Web/tests/*.test.mjs"
```

In der App nur mit eigenem Datenordner (`MITSCHNITT_DATA_DIR`) und `{"enabled": false}` in dessen `settings.json`.

| Nr. | Szenario | Erwartet | Prüfung |
|---|---|---|---|
| K-V1 | Datenordner der Version davor starten | Kanäle KI, Tech, Landwirtschaft mit Kacheln, Gewichten, Wichtigkeit; Folgen spielbar | Test, App |
| K-V2 | Kanal anlegen, Blickwinkel, Stichwort, Quelle zuordnen | unter 3 Minuten, ohne die App zu verlassen (SC-001) | App |
| K-V3 | Überblick aktualisieren | je Kanal Meldungen mit Satz, Quelle, Datum, Link; keine Folge, keine Benachrichtigung | Test, App |
| K-V4 | Rechner zum Termin aus | genau ein Überblicks-Lauf nach dem Start | Test |
| K-V5 | Termin während eines Podcast-Laufs | Überblicks-Lauf entfällt | Test |
| K-V6 | Quelle nur Landwirtschaft zuordnen | Meldungen nur dort, Abdeckung stimmt | Test, App |
| K-V7 | Suchauftrag einschalten | Websuche nur im Podcast-Lauf | Test, App |
| K-V8 | Folge mit 8 normalen Kanälen | mindestens 6 erwähnt, Höchstlänge gehalten (SC-006) | Test, Folge anhören |
| K-V9 | Obergrenze 10 bei 50 neuen Meldungen | 10 eingeordnet, 40 warten, Überblick nennt die Zahl | Test |
| K-V10 | Verbrauch nach einem Monat | Überblicks-Lauf höchstens ein Fünftel eines Podcast-Laufs (SC-007) | App, nach echtem Betrieb |
