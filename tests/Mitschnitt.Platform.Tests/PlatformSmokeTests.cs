using Mitschnitt.Platform.Updates;

namespace Mitschnitt.Platform.Tests;

public sealed class PlatformSmokeTests
{
    [Fact]
    public void Update_Quelle_ist_das_Mitschnitt_Repository()
    {
        Assert.Equal("https://github.com/BenjaminBiber/Mitschnitt", UpdateService.RepositoryUrl);
    }
}
