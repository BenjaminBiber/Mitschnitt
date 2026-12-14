using System.Net;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Core.Tests.Sources;

public class SourceHttpTests
{
    [Fact]
    public void Handler_entpackt_gzip_Deflate_und_Brotli()
    {
        using var handler = SourceHttp.CreateHandler();

        Assert.Equal(DecompressionMethods.All, handler.AutomaticDecompression);
    }

    [Fact]
    public void Client_traegt_Zeitlimit_und_User_Agent()
    {
        using var http = SourceHttp.Create(TimeSpan.FromSeconds(42), "Mitschnitt/9.9.9");

        Assert.Equal(TimeSpan.FromSeconds(42), http.Timeout);
        Assert.Equal("Mitschnitt/9.9.9", http.DefaultRequestHeaders.UserAgent.ToString());
    }
}
