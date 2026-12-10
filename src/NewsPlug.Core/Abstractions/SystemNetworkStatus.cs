using System.Net.NetworkInformation;

namespace NewsPlug.Core.Abstractions;

/// <summary>Netzstatus des Betriebssystems: irgendeine Netzwerkschnittstelle außer Loopback ist verbunden.</summary>
public sealed class SystemNetworkStatus : INetworkStatus
{
    /// <inheritdoc />
    public bool IsAvailable => NetworkInterface.GetIsNetworkAvailable();
}
