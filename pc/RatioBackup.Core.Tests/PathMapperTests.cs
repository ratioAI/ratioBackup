namespace RatioBackup.Core.Tests;

public class PathMapperTests
{
    [Fact] public void Plain() => Assert.Equal(@"DCIM\Camera\IMG_1.jpg", PathMapper.ToWindowsRelative("DCIM/Camera/IMG_1.jpg"));
    [Fact] public void EscapesInvalidChars() => Assert.Equal(@"Download\a%3Ab%3F.txt", PathMapper.ToWindowsRelative("Download/a:b?.txt"));
    [Fact] public void EscapesPercentItself() => Assert.Equal(@"Download\100%25.txt", PathMapper.ToWindowsRelative("Download/100%.txt"));
    [Fact] public void EscapesTrailingDotAndSpace() => Assert.Equal(@"Download\x%2E\y%20", PathMapper.ToWindowsRelative("Download/x./y "));
    [Fact] public void EscapesReservedNames() => Assert.Equal(@"Download\%43ON.txt", PathMapper.ToWindowsRelative("Download/CON.txt"));
    [Fact] public void EscapesReservedNamesCaseInsensitive() => Assert.Equal(@"Download\%6Eul", PathMapper.ToWindowsRelative("Download/nul"));
    [Fact] public void KeepsUnicode() => Assert.Equal(@"Pictures\Übersee ☀.jpg", PathMapper.ToWindowsRelative("Pictures/Übersee ☀.jpg"));

    // Windows behandelt auch diese Namen als Geräte, ältere Versionen sogar mit Leerzeichen vor der Endung.
    [Theory]
    [InlineData("Download/CON .txt", @"Download\%43ON .txt")]
    [InlineData("Download/COM¹.jpg", @"Download\%43OM¹.jpg")]
    [InlineData("Download/lpt³", @"Download\%6Cpt³")]
    [InlineData("Download/COM0.txt", @"Download\%43OM0.txt")]
    [InlineData("Download/CONIN$", @"Download\%43ONIN$")]
    [InlineData("Download/conout$.log", @"Download\%63onout$.log")]
    public void EscapesMoreReservedNames(string phonePath, string expected) =>
        Assert.Equal(expected, PathMapper.ToWindowsRelative(phonePath));

    [Theory]
    [InlineData("Download/a.txt:versteckt", @"Download\a.txt%3Aversteckt")]
    [InlineData("DCIM/C:/x", @"DCIM\C%3A\x")]
    public void EscapesStreamsAndDriveLetters(string phonePath, string expected) =>
        Assert.Equal(expected, PathMapper.ToWindowsRelative(phonePath));

    [Theory]
    [InlineData("../x")]
    [InlineData("/abs")]
    [InlineData("DCIM/../../x")]
    [InlineData("")]
    [InlineData("DCIM//x")]
    [InlineData("C:/x")]
    [InlineData("DCIM/./x")]
    [InlineData("DCIM\\x")]
    [InlineData("DCIM/x\0y")]
    [InlineData("C:")]
    [InlineData("c:x/y")]
    [InlineData("//server/share/x")]
    [InlineData("\\\\server\\share\\x")]
    [InlineData("DCIM/..")]
    [InlineData("DCIM/")]
    public void RejectsUnsafe(string p) => Assert.False(PathMapper.IsSafe(p));

    [Theory]
    [InlineData("Xiaomi 18 Pro", "Xiaomi 18 Pro")]
    [InlineData("..", ".%2E")]
    [InlineData("../x", "..%2Fx")]
    [InlineData(@"C:\Windows", @"C%3A%5CWindows")]
    [InlineData("NUL", "%4EUL")]
    [InlineData("a\nb", "a%0Ab")]
    public void ToFolderName_IsSingleSafeSegment(string name, string expected) => Assert.Equal(expected, PathMapper.ToFolderName(name));

    private static readonly string Backup = Path.Combine(Path.GetTempPath(), "Backup");

    [Fact]
    public void CombineInside_AcceptsNestedPath() =>
        Assert.Equal(Path.Combine(Backup, "DCIM", "a.jpg"), PathMapper.CombineInside(Backup, Path.Combine("DCIM", "a.jpg")));

    [Fact]
    public void CombineInside_AcceptsDriveRoot()
    {
        var driveRoot = Path.GetPathRoot(Path.GetTempPath())!;
        Assert.Equal(Path.Combine(driveRoot, "a.jpg"), PathMapper.CombineInside(driveRoot, "a.jpg"));
    }

    public static TheoryData<string> PathsLeavingBackup => new()
    {
        Path.Combine("..", "Backup2", "a.jpg"),   // gleicher Anfang, anderer Ordner
        Path.Combine("DCIM", "..", "..", "a.jpg"),
        Path.Combine(Path.GetTempPath(), "a.jpg"),
        "..",
        ".",
        "",
    };

    [Theory, MemberData(nameof(PathsLeavingBackup))]
    public void CombineInside_RejectsPathsLeavingFolder(string relative) =>
        Assert.Throws<ArgumentException>(() => PathMapper.CombineInside(Backup, relative));

    [Theory]
    [InlineData(@"C:\a.jpg")]
    [InlineData(@"\\server\share\a.jpg")]
    [InlineData(@"C:a.jpg")]
    [InlineData(@"\a.jpg")]
    public void CombineInside_RejectsWindowsSpecialPaths(string relative)
    {
        if (!OperatingSystem.IsWindows()) return;
        Assert.Throws<ArgumentException>(() => PathMapper.CombineInside(@"D:\Backup", relative));
    }

    [Fact] public void AcceptsNormal() => Assert.True(PathMapper.IsSafe("Android/media/com.whatsapp/WhatsApp/Media/a.jpg"));
}
