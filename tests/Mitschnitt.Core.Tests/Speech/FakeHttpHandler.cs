namespace Mitschnitt.Core.Tests.Speech;

/// <summary>HTTP-Fake: merkt sich Anfragen samt Inhalt und antwortet über eine Funktion.</summary>
public sealed class FakeHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public List<(HttpRequestMessage Request, string Body)> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add((request, body));
        var response = respond(request);
        response.RequestMessage ??= request;
        return response;
    }
}
