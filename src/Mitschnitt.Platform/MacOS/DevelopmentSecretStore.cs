using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Hosting;

namespace Mitschnitt.Platform.MacOS;

/// <summary>
/// Vorläufig bis zum Schlüsselbund (plan-mac-windows.md › Schritt 5): Schlüssel unverschlüsselt in
/// <c>secrets.dev.json</c> im Datenordner. Nur für Entwicklungsbuilds mit eigenem Datenordner.
/// </summary>
public sealed class DevelopmentSecretStore(AppPaths paths, ILogger<DevelopmentSecretStore> logger)
    : ProtectedFileSecretStore(Path.Combine(paths.Root, "secrets.dev.json"), new PlainSecretProtector(), logger);
