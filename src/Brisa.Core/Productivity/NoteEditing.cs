namespace Brisa.Core;

/// <summary>
/// The note text typed but not yet written to the settings. The panel debounces keystrokes into
/// one draft and applies it when typing pauses, before switching notes, and at every checkpoint
/// that saves the settings (panel dismissal, page change, closing Brisa), so no edit is lost.
/// </summary>
public sealed class NoteDraft
{
    string? noteId;
    string? text;

    public bool Pending => noteId != null;

    /// <summary>Records the latest text of <paramref name="id"/>, replacing an earlier draft.</summary>
    public void Edit(string id, string value)
    {
        noteId = id;
        text = value;
    }

    /// <summary>
    /// Writes the pending text (normalized once) to its note and to the legacy single-note field,
    /// then clears the draft. Returns false when nothing changed, including when the note no
    /// longer exists.
    /// </summary>
    public bool ApplyTo(DockSettings settings, DateTimeOffset now)
    {
        if (noteId is not { } id || text is not { } value)
            return false;
        noteId = null;
        text = null;
        int index = settings.Notes.FindIndex(n => n.Id == id);
        string normalized = NoteText.Normalize(value);
        if (index < 0 || settings.Notes[index].Text == normalized)
            return false;
        settings.Notes[index] = settings.Notes[index] with { Text = normalized, UpdatedAt = now };
        settings.Note = normalized;
        return true;
    }
}

public static class NoteEditing
{
    public const int Capacity = 100;
    public const int MaxLength = 10000;

    public static bool IsEmpty(NoteItem note) => string.IsNullOrWhiteSpace(note.Text);

    /// <summary>
    /// Returns an active empty note to write in, or adds one with <paramref name="newId"/>.
    /// Returns null when the collection is full.
    /// </summary>
    public static string? ReuseOrCreate(List<NoteItem> notes, string newId, DateTimeOffset now)
    {
        if (notes.FirstOrDefault(n => !n.Archived && IsEmpty(n)) is { } empty)
            return empty.Id;
        if (notes.Count >= Capacity)
            return null;
        notes.Add(new(newId, "", now));
        return newId;
    }

    /// <summary>
    /// Removes active notes that hold only whitespace, except <paramref name="keepId"/>. Such
    /// notes have no content, so nothing is lost. Returns whether any note was removed.
    /// </summary>
    public static bool DiscardEmpty(DockSettings settings, string? keepId)
    {
        if (settings.Notes.RemoveAll(n => n.Id != keepId && !n.Archived && IsEmpty(n)) == 0)
            return false;
        if (settings.Notes.Count == 0)
            settings.Note = "";
        return true;
    }

    /// <summary>
    /// Permanently deletes an archived note. Active notes must be archived first. When the last
    /// note goes, the legacy single-note field is cleared so it is not migrated back.
    /// </summary>
    public static bool DeleteArchived(DockSettings settings, string id)
    {
        int index = settings.Notes.FindIndex(n => n.Id == id && n.Archived);
        if (index < 0)
            return false;
        settings.Notes.RemoveAt(index);
        if (settings.Notes.Count == 0)
            settings.Note = "";
        return true;
    }

    public static bool SetArchived(List<NoteItem> notes, string id, bool archived)
    {
        int index = notes.FindIndex(n => n.Id == id);
        if (index < 0 || notes[index].Archived == archived)
            return false;
        notes[index] = notes[index] with { Archived = archived };
        return true;
    }

    /// <summary>
    /// The active empty note a new note would reuse, if any. A new note needs either this or
    /// room in the collection (<see cref="CanCreate"/>).
    /// </summary>
    public static string? ReusableEmpty(IEnumerable<NoteItem> notes) =>
        notes.FirstOrDefault(n => !n.Archived && IsEmpty(n))?.Id;

    /// <summary>Whether <see cref="ReuseOrCreate"/> would succeed.</summary>
    public static bool CanCreate(IReadOnlyCollection<NoteItem> notes) =>
        ReusableEmpty(notes) != null || notes.Count < Capacity;

    /// <summary>
    /// Whether <paramref name="note"/> contains <paramref name="search"/>, ignoring case and
    /// accents ("revision" finds "Revisión"). An empty or blank search matches every note.
    /// </summary>
    public static bool Matches(NoteItem note, string search)
    {
        string term = search.Trim();
        return term.Length == 0
            || System.Globalization.CultureInfo.InvariantCulture.CompareInfo.IndexOf(
                note.Text,
                term,
                System.Globalization.CompareOptions.IgnoreCase
                    | System.Globalization.CompareOptions.IgnoreNonSpace
            ) >= 0;
    }

    /// <summary>
    /// Notes in the active or archived view, most recently edited first; notes edited at the
    /// same instant keep a stable order by identifier.
    /// </summary>
    public static NoteItem[] View(IEnumerable<NoteItem> notes, bool archived, string search = "") =>
        notes
            .Where(n => n.Archived == archived && Matches(n, search))
            .OrderByDescending(n => n.UpdatedAt)
            .ThenBy(n => n.Id, StringComparer.Ordinal)
            .ToArray();

    /// <summary>
    /// The row that takes focus when <paramref name="id"/> leaves <paramref name="view"/>: the
    /// next row, or the previous one when it was the last. Null when it was the only row or is
    /// not in the view.
    /// </summary>
    public static string? Neighbor(IReadOnlyList<NoteItem> view, string id)
    {
        for (int i = 0; i < view.Count; i++)
            if (view[i].Id == id)
                return i + 1 < view.Count ? view[i + 1].Id
                    : i > 0 ? view[i - 1].Id
                    : null;
        return null;
    }
}
