using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;

namespace Mitschnitt.Core.Hosting;

/// <summary>
/// Single-Instance: unter Windows über einen benannten Mutex, auf macOS/Linux über eine gesperrte Datei. Ein zweiter
/// Start schickt seinen Befehl über eine Named Pipe an die laufende Instanz (research.md › R10). Die Pipe nimmt nur
/// Verbindungen desselben Nutzers an. Auf macOS/Linux ist die Pipe ein Unix-Socket im Temp-Ordner, dessen Pfad höchstens
/// 104 Zeichen lang sein darf; sie bekommt deshalb einen kurzen Namen aus einem Hash.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private const int MaxCommandLength = 64;

    private readonly string _pipeName;
    private readonly Mutex? _mutex;
    private readonly string? _lockPath;
    private FileStream? _lockFile;
    private bool _owned;

    /// <summary>
    /// Windows: Mutex <c>Local\&lt;name&gt;</c> und Pipe <c>&lt;name&gt;.pipe</c> (wie bisher).
    /// macOS/Linux: Sperrdatei <c>&lt;name&gt;.lock</c> in <paramref name="lockDirectory"/> (Standard: Temp-Ordner)
    /// und Pipe <c>mitschnitt-&lt;Hash&gt;</c> aus Name und Sperrordner.
    /// </summary>
    public SingleInstance(string name, string? lockDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (OperatingSystem.IsWindows())
        {
            _pipeName = name + ".pipe";
            _mutex = new Mutex(false, @"Local\" + name);
            return;
        }

        var directory = Path.GetFullPath(string.IsNullOrWhiteSpace(lockDirectory) ? Path.GetTempPath() : lockDirectory);
        _lockPath = Path.Combine(directory, name + ".lock");
        _pipeName = ShortPipeName(name, directory);
    }

    /// <summary>Kurzer Pipe-Name für macOS/Linux: <c>mitschnitt-</c> und 16 Hex-Zeichen aus Name und Sperrordner.</summary>
    public static string ShortPipeName(string name, string lockDirectory)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(name + "\n" + lockDirectory));
        return "mitschnitt-" + Convert.ToHexStringLower(hash, 0, 8);
    }

    /// <summary>Name je Windows-Nutzer, ohne Zeichen, die in Mutex- oder Pipe-Namen stören.</summary>
    public static string NameForCurrentUser()
    {
        var user = Environment.UserDomainName + "." + Environment.UserName;
        var safe = new StringBuilder(user.Length);
        foreach (var c in user)
        {
            safe.Append(char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_');
        }

        return "Mitschnitt." + safe;
    }

    /// <summary>
    /// Versucht, die erste Instanz zu werden. Ein verwaister Mutex gilt als frei; die Sperrdatei gibt das System beim
    /// Ende des Prozesses frei, auch nach einem Absturz.
    /// </summary>
    public bool TryAcquire()
    {
        if (_owned)
        {
            return true;
        }

        if (_mutex is not null)
        {
            try
            {
                _owned = _mutex.WaitOne(TimeSpan.Zero);
            }
            catch (AbandonedMutexException)
            {
                _owned = true;
            }

            return _owned;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_lockPath)!);
            // FileShare.None sperrt die Datei unter macOS/Linux mit flock; ein zweiter Prozess bekommt sie nicht.
            _lockFile = new FileStream(_lockPath!, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            _owned = true;
        }
        catch (IOException)
        {
            _owned = false;
        }

        return _owned;
    }

    /// <summary>
    /// Nimmt Befehle zweiter Starts entgegen, bis <paramref name="cancellationToken"/> abbricht. Die nächste Pipe wird
    /// angelegt, bevor die verbundene gelesen und geschlossen wird: Unter macOS/Linux teilen sich die Pipes eines Namens
    /// einen Socket, und ein Start, der sich in diesem Augenblick verbindet, ginge sonst verloren.
    /// </summary>
    public async Task ListenAsync(Action<InstanceCommand> onCommand, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(onCommand);
        var next = CreateServer();
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var server = next;
                try
                {
                    await server.WaitForConnectionAsync(cancellationToken);
                    next = CreateServer();
                    var command = Parse(await ReadLineAsync(server, cancellationToken));
                    if (command is { } known)
                    {
                        onCommand(known);
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
                catch (IOException)
                {
                    // Abgebrochene Verbindung eines zweiten Starts: nächste Verbindung abwarten.
                    if (ReferenceEquals(next, server))
                    {
                        next = CreateServer();
                    }
                }
                finally
                {
                    if (!ReferenceEquals(next, server))
                    {
                        await server.DisposeAsync();
                    }
                }
            }
        }
        finally
        {
            await next.DisposeAsync();
        }
    }

    private NamedPipeServerStream CreateServer() => new(
        _pipeName,
        PipeDirection.In,
        2,
        PipeTransmissionMode.Byte,
        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    /// <summary>Schickt einen Befehl an die laufende Instanz; <c>false</c>, wenn keine erreichbar war.</summary>
    public async Task<bool> SendAsync(InstanceCommand command, TimeSpan timeout, CancellationToken cancellationToken)
    {
        try
        {
            await using var client = new NamedPipeClientStream(
                ".",
                _pipeName,
                PipeDirection.Out,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await client.ConnectAsync(timeout, cancellationToken);
            var bytes = Encoding.UTF8.GetBytes(Format(command) + "\n");
            await client.WriteAsync(bytes, cancellationToken);
            await client.FlushAsync(cancellationToken);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
    }

    /// <summary>Text eines Befehls auf der Pipe.</summary>
    public static string Format(InstanceCommand command) => command switch
    {
        InstanceCommand.Show => "show",
        InstanceCommand.RunNow => "run-now",
        _ => throw new ArgumentOutOfRangeException(nameof(command), command, null),
    };

    /// <summary>Befehl aus dem Pipe-Text; <c>null</c> bei Unbekanntem.</summary>
    public static InstanceCommand? Parse(string? text) => text?.Trim() switch
    {
        "show" => InstanceCommand.Show,
        "run-now" => InstanceCommand.RunNow,
        _ => null,
    };

    /// <summary>Gibt Mutex bzw. Sperrdatei frei, falls diese Instanz sie hält.</summary>
    public void Dispose()
    {
        if (_owned && _mutex is not null)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // Freigabe von einem anderen Thread als dem Besitzer; der Mutex wird mit dem Prozess frei.
            }
        }

        _owned = false;
        _mutex?.Dispose();
        _lockFile?.Dispose();
        _lockFile = null;
    }

    private static async Task<string> ReadLineAsync(Stream stream, CancellationToken cancellationToken)
    {
        var buffer = new byte[MaxCommandLength];
        var length = 0;
        while (length < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(length), cancellationToken);
            if (read == 0)
            {
                break;
            }

            length += read;
            if (Array.IndexOf(buffer, (byte)'\n', length - read, read) >= 0)
            {
                break;
            }
        }

        var text = Encoding.UTF8.GetString(buffer, 0, length);
        var newline = text.IndexOf('\n');
        return newline >= 0 ? text[..newline] : text;
    }
}
