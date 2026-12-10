using Microsoft.Extensions.Logging;
using NewsPlug.Core.Abstractions;
using NewsPlug.Core.Hosting;

namespace NewsPlug.App.Platform;

/// <summary>Schlüssel DPAPI-verschlüsselt (CurrentUser) in <c>%AppData%\NewsPlug\secrets.dat</c>.</summary>
public sealed class DpapiSecretStore(AppPaths paths, ILogger<DpapiSecretStore> logger)
    : ProtectedFileSecretStore(paths.Secrets, new DpapiSecretProtector(), logger);
