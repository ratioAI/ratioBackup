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

    // Ein manipulierter Index (liegt im Sicherungsordner) darf nichts außerhalb verschieben, überschreiben oder löschen.
    private string PlantVictimAndIndex(string indexJson)
    {
        var victim = Path.Combine(_outer, "opfer.txt");
        Directory.CreateDirectory(Path.Combine(_root, ".ratiobackup"));
        File.WriteAllText(victim, "wichtig");
        File.WriteAllText(Path.Combine(_root, ".ratiobackup", "index.json"), indexJson);
        return victim;
    }

    /// <summary>Ob die Ablage den Pfad verweigert oder ignoriert, ist egal – nur die Datei draußen zählt.</summary>
    private static void IgnoreRefusal(Action action)
    {
        try { action(); } catch (ArgumentException) { }
    }

    private const string IndexPointingOutside =
        """{"Index":{"DCIM/a.jpg":{"Stored":"..\\..\\opfer.txt","Size":7,"MtimeMs":1}}}""";

    private const string TrashPointingOutside =
        """{"Trash":[{"Id":"x","PhonePath":"DCIM/a.jpg","Stored":"..\\opfer.txt","Day":"..","Size":7,"DeletedUtc":"2026-11-26T19:00:00Z"}]}""";

    [Fact]
    public void TamperedIndex_ManifestDoesNotMoveOutsideFile()
    {
        var victim = PlantVictimAndIndex(IndexPointingOutside);
        var s = new BackupStore(_root, "Xiaomi 18 Pro", () => _now);
        IgnoreRefusal(() => s.ApplyManifest(new ManifestRequest(new() { "DCIM" }, new())));
        Assert.Equal("wichtig", File.ReadAllText(victim));
    }

    [Fact]
    public async Task TamperedIndex_UploadDoesNotOverwriteOutsideFile()
    {
        var victim = PlantVictimAndIndex(IndexPointingOutside);
        var s = new BackupStore(_root, "Xiaomi 18 Pro", () => _now);
        try { await Put(s, "DCIM/a.jpg", new byte[] { 1, 2, 3 }); } catch (ArgumentException) { }
        Assert.Equal("wichtig", File.ReadAllText(victim));
    }

    [Fact]
    public void TamperedTrash_DeletePermanentlyLeavesOutsideFile()
    {
        var victim = PlantVictimAndIndex(TrashPointingOutside);
        var s = new BackupStore(_root, "Xiaomi 18 Pro", () => _now);
        IgnoreRefusal(() => s.DeletePermanently(new[] { "x" }));
        Assert.True(File.Exists(victim));
    }

    [Fact]
    public void TamperedTrash_RestoreLeavesOutsideFile()
    {
        var victim = PlantVictimAndIndex(TrashPointingOutside);
        var s = new BackupStore(_root, "Xiaomi 18 Pro", () => _now);
        IgnoreRefusal(() => s.Restore("x"));
        Assert.Equal("wichtig", File.ReadAllText(victim));
    }

    [Fact]
    public async Task DeviceName_Normal_KeepsFolderName()
    {
        var s = new BackupStore(_root, "Xiaomi 18 Pro", () => _now);
        await Put(s, "DCIM/a.jpg", new byte[] { 1 });
        Assert.True(File.Exists(Path.Combine(_root, "Xiaomi 18 Pro", "DCIM", "a.jpg")));
    }
}
