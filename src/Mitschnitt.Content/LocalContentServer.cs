using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Episodes;
using Mitschnitt.Host.Content;

namespace Mitschnitt.Content;

/// <summary>
/// Lokaler Server nach docs/plan-mac-windows.md › 3.2: Kestrel nur auf <c>127.0.0.1</c> mit zufälligem Port, nur
/// <c>GET</c>/<c>HEAD</c>, ausschließlich Dateien aus <c>wwwroot</c> und (unter <c>/media/</c>) aus dem Medienordner,
/// ohne Verzeichnislisten, mit Teilabrufen. Jeder Abruf braucht das beim Start erzeugte Kennzeichen: als <c>k</c> in der
/// Adresse der Startseite, danach als Cookie (<c>HttpOnly</c>, <c>SameSite=Strict</c>). Der <c>Host</c>-Kopf muss genau
/// <c>127.0.0.1:&lt;Port&gt;</c> sein. Die Bridge läuft nie über diesen Server.
/// </summary>
public sealed class LocalContentServer : IContentSource
{
    /// <summary>Name von Cookie und Adressparameter mit dem Kennzeichen.</summary>
    public const string TokenName = "k";

    // Ein WebView hält Verbindungen offen; ohne Frist wartet Kestrel darauf bis zur Abschaltfrist des Hosts (30 s).
    private static readonly TimeSpan _stopTimeout = TimeSpan.FromSeconds(2);

    private const string MediaPrefix = "/media/";

    private readonly string _wwwRoot;
    private readonly string _mediaRoot;
    private readonly ILogger _logger;
    private readonly byte[] _token = RandomNumberGenerator.GetBytes(32);
    private readonly FileExtensionContentTypeProvider _types = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private WebApplication? _app;
    private string _expectedHost = "";

    /// <summary>Erzeugt den Server; gestartet wird er mit <see cref="StartAsync"/>.</summary>
    /// <param name="wwwRoot">Ordner der Oberfläche.</param>
    /// <param name="mediaRoot">Medienordner (<c>AppPaths.Media</c>).</param>
    /// <param name="logger">Protokoll; abgelehnte Abrufe werden auf Stufe Debug notiert.</param>
    public LocalContentServer(string wwwRoot, string mediaRoot, ILogger<LocalContentServer> logger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(wwwRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaRoot);
        _wwwRoot = Path.GetFullPath(wwwRoot);
        _mediaRoot = Path.GetFullPath(mediaRoot);
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        Token = Convert.ToHexStringLower(_token);
    }

    /// <summary>Kennzeichen dieses Starts (nur für die Hülle und Tests).</summary>
    public string Token { get; }

    /// <inheritdoc />
    public Uri Origin { get; private set; } = new("http://127.0.0.1/");

    /// <inheritdoc />
    public Uri StartUrl => new(Origin, $"/index.html?{TokenName}={Token}");

    /// <inheritdoc />
    public string MediaBase => MediaPrefix;

    /// <inheritdoc />
    public bool IsStarted => _app is not null;

    /// <summary>Gebundene Adressen (Tests prüfen, dass es nur <c>127.0.0.1</c> ist).</summary>
    public IReadOnlyList<string> BoundAddresses { get; private set; } = [];

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_app is not null)
            {
                return;
            }

            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = _wwwRoot });
            builder.Logging.ClearProviders();
            // Ausdrücklich nur IPv4-Loopback: „localhost“ lauschte auch auf ::1 (Befund 12.3 Nr. 1).
            builder.WebHost.ConfigureKestrel(kestrel =>
            {
                kestrel.AddServerHeader = false;
                kestrel.Listen(IPAddress.Loopback, 0);
            });
            var app = builder.Build();
            app.Run(HandleAsync);
            await app.StartAsync(cancellationToken).ConfigureAwait(false);

            var addresses = app.Services.GetService(typeof(Microsoft.AspNetCore.Hosting.Server.IServer)) is Microsoft.AspNetCore.Hosting.Server.IServer server
                ? server.Features.Get<IServerAddressesFeature>()?.Addresses.ToList() ?? []
                : [];
            BoundAddresses = addresses;
            var port = new Uri(addresses.Single()).Port;
            Origin = new Uri($"http://127.0.0.1:{port}");
            _expectedHost = $"127.0.0.1:{port}";
            _app = app;
            _logger.LogInformation("Lokaler Server für die Oberfläche lauscht auf {Origin}.", Origin);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Hält den Server an; offene Verbindungen des WebViews werden nach kurzer Frist getrennt.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_app is { } app)
        {
            _app = null;
            using var timeout = new CancellationTokenSource(_stopTimeout);
            await app.StopAsync(timeout.Token).ConfigureAwait(false);
            await app.DisposeAsync().ConfigureAwait(false);
        }

        _gate.Dispose();
    }

    private async Task HandleAsync(HttpContext context)
    {
        var request = context.Request;
        var response = context.Response;
        response.Headers.CacheControl = "no-store";
        response.Headers["X-Content-Type-Options"] = "nosniff";
        response.Headers["Referrer-Policy"] = "no-referrer";

        if (!string.Equals(request.Host.Value, _expectedHost, StringComparison.Ordinal))
        {
            Reject(context, StatusCodes.Status400BadRequest, "Host-Kopf");
            return;
        }

        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method))
        {
            response.Headers.Allow = "GET, HEAD";
            Reject(context, StatusCodes.Status405MethodNotAllowed, "Methode");
            return;
        }

        if (Matches(request.Query[TokenName].ToString()))
        {
            response.Cookies.Append(TokenName, Token, new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Strict,
                Path = "/",
                IsEssential = true,
            });
        }
        else if (!Matches(request.Cookies[TokenName]))
        {
            Reject(context, StatusCodes.Status403Forbidden, "Kennzeichen");
            return;
        }

        var file = Resolve(request.Path.Value);
        if (file is null)
        {
            Reject(context, StatusCodes.Status404NotFound, "Pfad");
            return;
        }

        if (!_types.TryGetContentType(file, out var contentType))
        {
            contentType = "application/octet-stream";
        }

        await Results.File(file, contentType, enableRangeProcessing: true).ExecuteAsync(context).ConfigureAwait(false);
    }

    /// <summary>Datei zum Pfad der Anfrage oder <c>null</c>, wenn sie nicht ausgeliefert werden darf.</summary>
    private string? Resolve(string? requestPath)
    {
        var path = string.IsNullOrEmpty(requestPath) || requestPath == "/" ? "/index.html" : requestPath;
        string root;
        string relative;
        if (path.StartsWith(MediaPrefix, StringComparison.Ordinal))
        {
            root = _mediaRoot;
            relative = path[MediaPrefix.Length..];
            // Gleiche Regeln wie für die Adressen der Folgen: kein „..“, nichts Absolutes.
            var media = MediaUrl.FullPath(_mediaRoot, relative);
            return media is not null && IsInside(root, media) && File.Exists(media) ? media : null;
        }

        root = _wwwRoot;
        relative = path.TrimStart('/');
        var segments = relative.Split('/');
        if (segments.Any(s => s.Length == 0 || s is "." or ".." || s.Contains('\\') || s.Contains(':')))
        {
            return null;
        }

        var full = Path.GetFullPath(Path.Combine([root, .. segments]));
        return IsInside(root, full) && File.Exists(full) ? full : null;
    }

    private static bool IsInside(string root, string full)
    {
        var prefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        return Path.GetFullPath(full).StartsWith(prefix, StringComparison.Ordinal);
    }

    private bool Matches(string? candidate)
    {
        if (string.IsNullOrEmpty(candidate) || candidate.Length != Token.Length)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(candidate), Encoding.ASCII.GetBytes(Token));
    }

    private void Reject(HttpContext context, int status, string reason)
    {
        _logger.LogDebug("Abruf {Method} {Path} abgelehnt ({Status}, {Reason}).", context.Request.Method, context.Request.Path.Value, status, reason);
        context.Response.StatusCode = status;
    }
}
