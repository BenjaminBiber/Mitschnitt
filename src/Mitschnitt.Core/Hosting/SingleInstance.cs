using System.IO.Pipes;
using System.Text;

namespace Mitschnitt.Core.Hosting;

/// <summary>
/// Single-Instance über einen benannten Mutex; ein zweiter Start schickt seinen Befehl über eine Named Pipe
/// an die laufende Instanz (research.md › R10). Die Pipe nimmt nur Verbindungen desselben Nutzers an.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private const int MaxCommandLength = 64;

    private readonly string _pipeName;
    private readonly Mutex _mutex;
    private bool _owned;

    /// <summary>Mutex <c>Local\&lt;name&gt;</c> und Pipe <c>&lt;name&gt;.pipe</c>.</summary>
    public SingleInstance(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _pipeName = name + ".pipe";
        _mutex = new Mutex(false, @"Local\" + name);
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

    /// <summary>Versucht, die erste Instanz zu werden. Ein verwaister Mutex gilt als frei.</summary>
    public bool TryAcquire()
    {
        if (_owned)
        {
            return true;
        }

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

    /// <summary>Nimmt Befehle zweiter Starts entgegen, bis <paramref name="cancellationToken"/> abbricht.</summary>
    public async Task ListenAsync(Action<InstanceCommand> onCommand, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(onCommand);
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(
                    _pipeName,
                    PipeDirection.In,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync(cancellationToken);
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
            }
        }
    }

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

    /// <summary>Gibt den Mutex frei, falls diese Instanz ihn hält.</summary>
    public void Dispose()
    {
        if (_owned)
        {
            _owned = false;
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // Freigabe von einem anderen Thread als dem Besitzer; der Mutex wird mit dem Prozess frei.
            }
        }

        _mutex.Dispose();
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
