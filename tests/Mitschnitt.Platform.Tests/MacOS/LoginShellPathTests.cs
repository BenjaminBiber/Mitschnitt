using Microsoft.Extensions.Logging.Abstractions;
using Mitschnitt.Platform.MacOS;

namespace Mitschnitt.Platform.Tests.MacOS;

public sealed class LoginShellPathTests
{
    [Fact]
    public void PATH_zwischen_den_Markierungen_trotz_Ausgaben_der_Anmeldeskripte()
    {
        var output = "Willkommen!\n__MITSCHNITT_PATH_BEGIN__/opt/homebrew/bin:/Users/b/.local/bin::relativ:/usr/bin:/opt/homebrew/bin__MITSCHNITT_PATH_END__";

        Assert.Equal(["/opt/homebrew/bin", "/Users/b/.local/bin", "/usr/bin"], LoginShellPath.Parse(output));
    }

    [Fact]
    public void Ohne_Markierungen_keine_Verzeichnisse()
    {
        Assert.Empty(LoginShellPath.Parse("zsh: command not found"));
    }

    [Theory]
    [InlineData("/bin/bash", "/bin/bash")]
    [InlineData(null, "/bin/zsh")]
    [InlineData("", "/bin/zsh")]
    [InlineData("fish", "/bin/zsh")]
    public void Shell_des_Nutzers_sonst_zsh(string? variable, string expected)
    {
        Assert.Equal(expected, LoginShellPath.ShellFor(variable));
    }

    [Fact]
    public void Login_Shell_wird_einmal_mit_Argumenten_statt_Befehlszeile_gefragt()
    {
        var runner = new FakeProcessRunner
        {
            Respond = (_, _, _) => new ProcessRun(0, "__MITSCHNITT_PATH_BEGIN__/a:/b__MITSCHNITT_PATH_END__", string.Empty),
        };
        var source = new LoginShellPath(runner, NullLogger<LoginShellPath>.Instance);

        Assert.Equal(["/a", "/b"], source.Directories());
        Assert.Equal(["/a", "/b"], source.Directories());
        var call = Assert.Single(runner.Calls);
        Assert.Equal("-l", call.Arguments[0]);
        Assert.Equal("-c", call.Arguments[1]);
    }

    [Fact]
    public void Haengende_Shell_ergibt_keine_Verzeichnisse()
    {
        var runner = new FakeProcessRunner { Respond = (_, _, _) => new ProcessRun(-1, string.Empty, string.Empty, TimedOut: true) };

        Assert.Empty(new LoginShellPath(runner, NullLogger<LoginShellPath>.Instance).Directories());
    }
}
