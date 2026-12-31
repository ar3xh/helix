using System.Net;
using System.Security.Cryptography;
using System.Text;
using Helix.Core.Updates;
using Xunit;

namespace Helix.Core.Tests;

public class UpdateDownloaderTests : IDisposable
{
    private const string SetupName = "Helix-Setup-1.2.0.exe";
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "helix-update-test-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public async Task DownloadAsync_SavesTheSetupAndReportsProgress()
    {
        byte[] bytes = Encoding.UTF8.GetBytes("helix setup content");
        string hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        UpdateInfo info = Info(SetupName, hash);
        var progress = new RecordingProgress();
        using var http = new HttpClient(new FakeHandler(bytes));

        string path = await UpdateDownloader.DownloadAsync(info, _directory, http, progress);

        Assert.Equal(Path.Combine(_directory, SetupName), path);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(path));
        Assert.NotEmpty(progress.Values);
        Assert.Equal(1.0, progress.Values[^1]);
        Assert.False(File.Exists(path + ".part"));
    }

    [Fact]
    public async Task DownloadAsync_RejectsAFileWithTheWrongHash()
    {
        byte[] bytes = Encoding.UTF8.GetBytes("helix setup content");
        UpdateInfo info = Info(SetupName, new string('0', 64));
        using var http = new HttpClient(new FakeHandler(bytes));

        await Assert.ThrowsAsync<UpdateDownloadException>(
            () => UpdateDownloader.DownloadAsync(info, _directory, http));

        Assert.False(File.Exists(Path.Combine(_directory, SetupName)));
        Assert.False(File.Exists(Path.Combine(_directory, SetupName + ".part")));
    }

    [Fact]
    public async Task DownloadAsync_NeedsASetupAsset()
    {
        UpdateInfo info = new(new Version(1, 2, 0), "v1.2.0", "https://github.com/ar3xh/helix/releases/tag/v1.2.0", null);
        using var http = new HttpClient(new FakeHandler(Array.Empty<byte>()));

        await Assert.ThrowsAsync<UpdateDownloadException>(
            () => UpdateDownloader.DownloadAsync(info, _directory, http));
    }

    [Fact]
    public async Task DownloadAsync_RemovesOlderSetupsFromTheFolder()
    {
        Directory.CreateDirectory(_directory);
        string old = Path.Combine(_directory, "Helix-Setup-1.1.0.exe");
        await File.WriteAllTextAsync(old, "old");
        byte[] bytes = Encoding.UTF8.GetBytes("new setup");
        UpdateInfo info = Info(SetupName, null);
        using var http = new HttpClient(new FakeHandler(bytes));

        await UpdateDownloader.DownloadAsync(info, _directory, http);

        Assert.False(File.Exists(old));
        Assert.True(File.Exists(Path.Combine(_directory, SetupName)));
    }

    private static UpdateInfo Info(string name, string? sha256) =>
        new(
            new Version(1, 2, 0),
            "v1.2.0",
            "https://github.com/ar3xh/helix/releases/tag/v1.2.0",
            null,
            "https://example.test/" + name,
            name,
            0,
            sha256);

    private sealed class RecordingProgress : IProgress<double>
    {
        public List<double> Values { get; } = new();

        public void Report(double value) => Values.Add(value);
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly byte[] _bytes;

        public FakeHandler(byte[] bytes) => _bytes = bytes;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_bytes) });
    }
}
