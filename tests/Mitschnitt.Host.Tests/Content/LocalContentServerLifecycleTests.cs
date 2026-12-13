using Microsoft.Extensions.Logging.Abstractions;
using Mitschnitt.Content;

namespace Mitschnitt.Host.Tests.Content;

public sealed class LocalContentServerLifecycleTests
{
    [Fact]
    public async Task Laeuft_erst_nach_dem_Start_und_startet_nur_einmal()
    {
        var root = Path.Combine(Path.GetTempPath(), "mitschnitt-content-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            await using var server = new LocalContentServer(root, root, NullLogger<LocalContentServer>.Instance);
            Assert.False(server.IsStarted);

            await server.StartAsync(TestContext.Current.CancellationToken);
            var origin = server.Origin;
            await server.StartAsync(TestContext.Current.CancellationToken);

            Assert.True(server.IsStarted);
            Assert.Equal(origin, server.Origin);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Jeder_Start_hat_ein_eigenes_Kennzeichen()
    {
        await using var first = new LocalContentServer("/tmp", "/tmp", NullLogger<LocalContentServer>.Instance);
        await using var second = new LocalContentServer("/tmp", "/tmp", NullLogger<LocalContentServer>.Instance);

        Assert.Equal(64, first.Token.Length);
        Assert.NotEqual(first.Token, second.Token);
    }
}
