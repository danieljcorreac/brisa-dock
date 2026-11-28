namespace Brisa.Core;

/// <summary>Glyph steps of the sound tile, from a read-only output reading.</summary>
public enum VolumeStep
{
    Muted,
    Silent,
    Low,
    Medium,
    High,
}

public static class SoundLevels
{
    public static VolumeStep Step(int volume, bool muted) =>
        muted ? VolumeStep.Muted
        : volume <= 0 ? VolumeStep.Silent
        : volume < 34 ? VolumeStep.Low
        : volume < 67 ? VolumeStep.Medium
        : VolumeStep.High;

    /// <summary>
    /// Friendly application name from version information: the file description, then the
    /// product name, then the process name without ".exe". Blank values are skipped.
    /// </summary>
    public static string AppName(string? description, string? product, string process)
    {
        foreach (var candidate in new[] { description, product })
            if (!string.IsNullOrWhiteSpace(candidate))
                return candidate.Trim();
        string name = process.Trim();
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }

    /// <summary>
    /// Adds a counter to names that repeat, in order: "Chrome", "Chrome (2)", "Chrome (3)".
    /// </summary>
    public static IReadOnlyList<string> Distinct(IReadOnlyList<string> names)
    {
        var seen = new Dictionary<string, int>(StringComparer.CurrentCultureIgnoreCase);
        var result = new string[names.Count];
        for (int i = 0; i < names.Count; i++)
        {
            int count = seen.GetValueOrDefault(names[i]) + 1;
            seen[names[i]] = count;
            result[i] = count == 1 ? names[i] : $"{names[i]} ({count})";
        }
        return result;
    }
}
