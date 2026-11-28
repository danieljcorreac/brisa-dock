namespace Brisa.Core;

/// <summary>A ready drive: its root ("C:\"), volume label (may be empty) and space in bytes.</summary>
public sealed record DriveSummary(string Root, string Label, long Free, long Total);

/// <summary>One option of the storage drive picker; unavailable when the saved drive is missing.</summary>
public sealed record DriveChoice(string Root, string Label, long Free, long Total, bool Available)
{
    /// <summary>The drive letter as shown ("C:").</summary>
    public string Letter => Root.TrimEnd('\\');
}

public static class DriveChoices
{
    /// <summary>
    /// The ready drives in their reported order, followed by the saved drive when it is not
    /// among them, so a disconnected choice stays visible and selected.
    /// </summary>
    public static IReadOnlyList<DriveChoice> Merge(IEnumerable<DriveSummary> ready, string saved)
    {
        var choices = new List<DriveChoice>();
        foreach (var drive in ready)
            if (
                !choices.Any(c =>
                    string.Equals(c.Root, drive.Root, StringComparison.OrdinalIgnoreCase)
                )
            )
                choices.Add(new(drive.Root, drive.Label.Trim(), drive.Free, drive.Total, true));
        if (
            !string.IsNullOrWhiteSpace(saved)
            && !choices.Any(c => string.Equals(c.Root, saved, StringComparison.OrdinalIgnoreCase))
        )
            choices.Add(new(saved, "", 0, 0, false));
        return choices;
    }

    /// <summary>Index of the saved drive among <paramref name="choices"/>; -1 when absent.</summary>
    public static int IndexOf(IReadOnlyList<DriveChoice> choices, string saved)
    {
        for (int i = 0; i < choices.Count; i++)
            if (string.Equals(choices[i].Root, saved, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }
}
