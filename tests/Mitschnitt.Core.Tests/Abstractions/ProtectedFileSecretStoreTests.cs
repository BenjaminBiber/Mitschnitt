using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Abstractions;

namespace Mitschnitt.Core.Tests.Abstractions;

public sealed class ProtectedFileSecretStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "mitschnitt-secrets-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_directory, "secrets.dat");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void SetThenGet_RoundTripsAcrossInstances()
    {
        new ProtectedFileSecretStore(FilePath, new XorProtector()).Set("ElevenLabs", "sk-123");

        var store = new ProtectedFileSecretStore(FilePath, new XorProtector());

        Assert.Equal("sk-123", store.Get("elevenlabs"));
        Assert.True(store.Has("ELEVENLABS"));
        Assert.False(store.Has("x"));
    }

    [Fact]
    public void File_DoesNotContainPlainValue()
    {
        new ProtectedFileSecretStore(FilePath, new XorProtector()).Set("github", "geheim-wert");

        var content = Encoding.UTF8.GetString(File.ReadAllBytes(FilePath));
        Assert.DoesNotContain("geheim-wert", content);
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void Clear_RemovesOnlyThatService()
    {
        var store = new ProtectedFileSecretStore(FilePath, new XorProtector());
        store.Set("x", "a");
        store.Set("reddit", "b");

        store.Clear("x");
        store.Clear("unbekannt");

        Assert.Null(store.Get("x"));
        Assert.Equal("b", store.Get("reddit"));
    }

    [Fact]
    public void UnreadableFile_IsTreatedAsEmpty()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllBytes(FilePath, [1, 2, 3]);
        var store = new ProtectedFileSecretStore(FilePath, new FailingProtector());

        Assert.Null(store.Get("x"));
    }

    [Fact]
    public void Logs_NeverContainValue()
    {
        var logger = new RecordingLogger();
        var store = new ProtectedFileSecretStore(FilePath, new XorProtector(), logger);

        store.Set("x", "streng-geheim");
        store.Get("x");
        store.Clear("x");

        Assert.NotEmpty(logger.Messages);
        Assert.All(logger.Messages, m => Assert.DoesNotContain("streng-geheim", m));
    }

    [Fact]
    public void Set_RejectsEmptyValue()
    {
        var store = new ProtectedFileSecretStore(FilePath, new XorProtector());

        Assert.Throws<ArgumentException>(() => store.Set("x", " "));
    }

    private sealed class XorProtector : ISecretProtector
    {
        public byte[] Protect(byte[] plain) => plain.Select(b => (byte)(b ^ 0x5A)).ToArray();

        public byte[] Unprotect(byte[] protectedData) => Protect(protectedData);
    }

    private sealed class FailingProtector : ISecretProtector
    {
        public byte[] Protect(byte[] plain) => plain;

        public byte[] Unprotect(byte[] protectedData) => throw new CryptographicException("kaputt");
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception) + exception);
        }
    }
}
