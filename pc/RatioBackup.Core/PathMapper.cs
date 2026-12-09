using System.Text;

namespace RatioBackup.Core;

/// <summary>Übersetzt Handy-Pfade (mit '/') in sichere relative Windows-Pfade.</summary>
public static class PathMapper
{
    // Windows zählt auch hochgestellte Ziffern als Ziffern: COM¹ ist ein Gerät wie COM1.
    private static readonly HashSet<string> ReservedNames = new(
        new[] { "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$" }
            .Concat(from port in new[] { "COM", "LPT" } from digit in "0123456789¹²³" select port + digit),
        StringComparer.OrdinalIgnoreCase);

    // '%' gehört dazu, damit die Maskierung eindeutig bleibt; '/' kommt nur in Ordnernamen vor.
    private const string Invalid = "<>:\"/\\|?*%";

    public static bool IsSafe(string phonePath)
    {
        if (string.IsNullOrEmpty(phonePath) || phonePath.StartsWith('/') || phonePath.Contains('\\'))
            return false;
        var parts = phonePath.Split('/');
        if (StartsWithDriveLetter(parts[0])) return false;
        foreach (var part in parts)
        {
            if (part.Length == 0 || part == "." || part == "..") return false;
            if (part.Any(c => c < 0x20)) return false;
        }
        return true;
    }

    private static bool StartsWithDriveLetter(string segment) =>
        segment.Length >= 2 && segment[1] == ':' && char.IsLetter(segment[0]);

    public static string ToWindowsRelative(string phonePath)
    {
        if (!IsSafe(phonePath)) throw new ArgumentException($"Unzulässiger Pfad: {phonePath}", nameof(phonePath));
        return string.Join('\\', phonePath.Split('/').Select(EscapeSegment));
    }

    /// <summary>Voller Pfad von <paramref name="relative"/> unter <paramref name="folder"/>; wirft, wenn er den Ordner verlässt.</summary>
    /// <remarks>Verglichen wird mit abschließendem Trenner, sonst gälte "C:\Backup2" als Teil von "C:\Backup".</remarks>
    public static string CombineInside(string folder, string relative)
    {
        var root = Path.GetFullPath(folder);
        if (!Path.EndsInDirectorySeparator(root)) root += Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(root, relative));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!full.StartsWith(root, comparison) || full.Length == root.Length)
            throw new ArgumentException($"Pfad liegt außerhalb von {folder}: {relative}", nameof(relative));
        return full;
    }

    /// <summary>Ein einzelner sicherer Ordnername, z. B. aus dem Gerätenamen, den das Handy beim Koppeln schickt.</summary>
    public static string ToFolderName(string name)
    {
        if (string.IsNullOrEmpty(name)) throw new ArgumentException("Leerer Ordnername", nameof(name));
        return EscapeSegment(name);
    }

    private static string EscapeSegment(string segment)
    {
        var sb = new StringBuilder(segment.Length);
        foreach (var c in segment)
            sb.Append(c < 0x20 || Invalid.Contains(c) ? Hex(c) : c.ToString());

        var result = sb.ToString();
        // Ältere Windows-Versionen ignorieren Leerzeichen vor der Endung: "CON .txt" ist dort CON.
        var stem = result.Split('.')[0].TrimEnd(' ');
        if (ReservedNames.Contains(stem))
            result = Hex(result[0]) + result[1..];

        var last = result[^1];
        if (last == '.' || last == ' ')
            result = result[..^1] + Hex(last);
        return result;
    }

    private static string Hex(char c) => "%" + ((int)c).ToString("X2");
}
