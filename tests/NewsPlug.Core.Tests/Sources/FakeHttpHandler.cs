using System.Net;
using System.Text;

namespace NewsPlug.Core.Tests.Sources;

/// <summary>Beantwortet Anfragen mit gespeicherten Antworten und merkt sich die Anfragen.</summary>
public sealed class FakeHttpHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

    public FakeHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        _respond = respond;
    }

    public List<HttpRequestMessage> Requests { get; } = [];

    /// <summary>Handler, der immer die gespeicherte Antwort <paramref name="file"/> liefert.</summary>
    public static FakeHttpHandler WithFile(string file) => new(_ => Ok(Load(file)));

    /// <summary>Inhalt einer Datei aus <c>Sources/Responses</c>.</summary>
    public static string Load(string file) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Sources", "Responses", file));

    public static HttpResponseMessage Ok(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8),
    };

    public HttpClient Client() => new(this);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Requests.Add(request);
        var response = _respond(request);
        response.RequestMessage ??= request;
        return Task.FromResult(response);
    }
}
