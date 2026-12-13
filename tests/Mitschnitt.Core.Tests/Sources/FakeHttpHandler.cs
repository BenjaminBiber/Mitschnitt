using System.Net;
using System.Text;

namespace Mitschnitt.Core.Tests.Sources;

/// <summary>Beantwortet Anfragen über eine Funktion und merkt sich alle Anfragen samt Inhalt.</summary>
public sealed class FakeHttpHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

    public FakeHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        _respond = respond;
    }

    public List<HttpRequestMessage> Requests { get; } = [];

    public List<string?> Bodies { get; } = [];

    /// <summary>Handler, der immer die gespeicherte Antwort <paramref name="file"/> liefert.</summary>
    public static FakeHttpHandler WithFile(string file) => new(_ => Ok(Load(file)));

    /// <summary>Inhalt einer Datei aus <c>Sources/Responses</c>.</summary>
    public static string Load(string file) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Sources", "Responses", file));

    public static HttpResponseMessage Ok(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8),
    };

    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    public HttpClient Client() => new(this);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Requests.Add(request);
        Bodies.Add(request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken));
        var response = _respond(request);
        response.RequestMessage ??= request;
        return response;
    }
}
