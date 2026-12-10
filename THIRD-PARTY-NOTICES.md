# Third-Party Notices

Mitschnitt (Repository NewsPlug) steht unter der [MIT-Lizenz](LICENSE). Es enthält bzw. verwendet die folgenden Komponenten Dritter.
Die Versionen der NuGet-Pakete stehen in [`Directory.Packages.props`](Directory.Packages.props).

## Mitgelieferte Web-Komponenten

| Komponente | Lizenz | Ort im Repo |
|---|---|---|
| [Material Icons](https://github.com/google/material-design-icons) (Google), Schrift | Apache License 2.0 | `src/NewsPlug.App/Web/wwwroot/fonts/MaterialIcons-Regular.woff2`, Lizenztext liegt daneben |
| [Archivo](https://github.com/Omnibus-Type/Archivo) (Omnibus-Type), variable Schrift | SIL Open Font License 1.1 | `src/NewsPlug.App/Web/wwwroot/fonts/archivo-latin-wdth-normal.woff2`, `archivo-latin-ext-wdth-normal.woff2`, Lizenztext `LICENSE-archivo.txt` daneben |

Die Schriften werden mit der App ausgeliefert und nicht zur Laufzeit von einem CDN geladen.

## NuGet-Pakete

| Paket | Lizenz | Verwendung |
|---|---|---|
| [NAudio](https://github.com/naudio/NAudio) | MIT | App/Core, MP3-Verkettung und -Kodierung |
| Microsoft.Web.WebView2 | Microsoft-Softwarelizenz (BSD-artig, siehe Paket) | App, eingebettete Oberfläche |
| H.NotifyIcon.Wpf | MIT | App, Tray-Icon |
| CommunityToolkit.Mvvm | MIT | App |
| Microsoft.Extensions.Hosting, Microsoft.Extensions.Http | MIT | App, Hintergrunddienste, HTTP |
| Microsoft.Data.Sqlite | MIT | Core, Speicherung |
| System.Security.Cryptography.ProtectedData | MIT | App, DPAPI für Schlüssel |
| Serilog, Serilog.Extensions.Logging | Apache License 2.0 | Logging |
| Serilog.Sinks.File | Apache License 2.0 | Logging in Dateien |
| [Velopack](https://velopack.io) | MIT | Installer und Auto-Update |
| xunit.v3 | Apache License 2.0 | nur Tests |
| Microsoft.NET.Test.Sdk | MIT | nur Tests |
| Microsoft.Extensions.TimeProvider.Testing | MIT | nur Tests |

## Extern, nicht mitgeliefert

- **WebView2-Runtime** (Microsoft Edge WebView2, Evergreen) wird vom System bzw. vom Installer bereitgestellt
  und unterliegt der Microsoft-Lizenz dazu.
- **`claude`-CLI** (Claude Code) installiert der Nutzer selbst; sie unterliegt den Bedingungen von Anthropic.
