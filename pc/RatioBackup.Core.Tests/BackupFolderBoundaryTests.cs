using System.Security.Cryptography;

namespace RatioBackup.Core.Tests;

/// <summary>Nichts, was vom Handy kommt, darf außerhalb des Sicherungsordners schreiben oder löschen.</summary>
public sealed class BackupFolderBoundaryTests : IDisposable
{
    private readonly string _outer = Path.Combine(Path.GetTempPath(), "rbb-" + Guid.NewGuid().ToString("N"));
    private readonly string _root;
    private readonly DateTime _now = new(2026, 11, 26, 19, 0, 0, DateTimeKind.Utc);
    private const long Mtime = 1764180000000;

    public BackupFolderBoundaryTests() => _root = Path.Combine(_outer, "Sicherung");

    public void Dispose() { try { Directory.Delete(_outer, true); } catch { } }

    private static string Sha(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();

    private static Task<UploadResult> Put(BackupStore s, string path, byte[] data)
        => s.WriteAsync(path, data.Length, Mtime, 0, new MemoryStream(data), Sha(data));

    private string[] FilesOutsideRoot() =>
        Directory.EnumerateFiles(_outer, "*", SearchOption.AllDirectories)
            .Where(f => !f.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .ToArray();

    // Der Gerätename kommt beim Koppeln vom Handy und wird zum Ordnernamen.
    [Theory]
    [InlineData("..")]
    [InlineData("../draussen")]
    [InlineData(@"..\draussen")]
    public async Task DeviceName_CannotLeaveBackupFolder(string deviceName)
    {
        var s = new BackupStore(_root, deviceName, () => _now);
        Assert.Equal(UploadOutcome.Complete, (await Put(s, "DCIM/a.jpg", new byte[] { 1, 2, 3 })).Outcome);
        Assert.Empty(FilesOutsideRoot());
        Assert.Single(Directory.EnumerateFiles(_root, "a.jpg", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task DeviceName_AbsolutePath_StaysInsideBackupFolder()
    {
        var s = new BackupStore(_root, Path.Combine(_outer, "absolut"), () => _now);
        await Put(s, "DCIM/a.jpg", new byte[] { 1 });
        Assert.Empty(FilesOutsideRoot());
    }

    [Theory]
    [InlineData("_Papierkorb")]
    [InlineData(".ratiobackup")]
    public async Task DeviceName_CannotTakeOverInternalFolders(string deviceName)
    {
        var s = new BackupStore(_root, deviceName, () => _now);
        await Put(s, "DCIM/a.jpg", new byte[] { 1 });
        var stored = Directory.EnumerateFiles(_root, "a.jpg", SearchOption.AllDirectories).Single();
        Assert.False(stored.StartsWith(Path.Combine(_root, deviceName) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase), stored);
    }

    [Fact]
    public async Task DeviceName_Normal_KeepsFolderName()
    {
        var s = new BackupStore(_root, "Xiaomi 18 Pro", () => _now);
        await Put(s, "DCIM/a.jpg", new byte[] { 1 });
        Assert.True(File.Exists(Path.Combine(_root, "Xiaomi 18 Pro", "DCIM", "a.jpg")));
    }
}
