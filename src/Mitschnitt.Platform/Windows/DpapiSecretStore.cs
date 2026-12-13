using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Hosting;

namespace Mitschnitt.Platform.Windows;

/// <summary>Schlüssel DPAPI-verschlüsselt (CurrentUser) in <c>%AppData%\Mitschnitt\secrets.dat</c>.</summary>
public sealed class DpapiSecretStore(AppPaths paths, ILogger<DpapiSecretStore> logger)
    : ProtectedFileSecretStore(paths.Secrets, new DpapiSecretProtector(), logger);
