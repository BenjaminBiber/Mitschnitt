namespace Mitschnitt.Core.Abstractions;

/// <summary>Ob das Netz erreichbar ist; die Vorprüfung hält den Lauf ohne Netz an.</summary>
public interface INetworkStatus
{
    /// <summary>true, wenn eine Netzverbindung besteht.</summary>
    bool IsAvailable { get; }
}
