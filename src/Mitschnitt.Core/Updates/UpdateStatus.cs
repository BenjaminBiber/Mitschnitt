using System.Text.Json.Serialization;

namespace Mitschnitt.Core.Updates;

/// <summary>Phase des Update-Vorgangs; über die Bridge als Name (z. B. <c>UpToDate</c>) übertragen.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<UpdateStatus>))]
public enum UpdateStatus
{
    /// <summary>Noch nicht geprüft.</summary>
    Idle,

    /// <summary>Läuft nicht aus dem Installer (z. B. aus dem Entwicklungsordner); keine Updates.</summary>
    NotInstalled,

    /// <summary>Anfrage an GitHub läuft.</summary>
    Checking,

    /// <summary>Die installierte Version ist die neueste.</summary>
    UpToDate,

    /// <summary>Neuere Version gefunden, noch nicht geladen.</summary>
    Available,

    /// <summary>Neue Version wird heruntergeladen.</summary>
    Downloading,

    /// <summary>Geladen; die Installation beginnt mit dem Neustart.</summary>
    Ready,

    /// <summary>Prüfen oder Laden ist fehlgeschlagen.</summary>
    Error,
}
