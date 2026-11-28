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

    /// <summary>Notes in the active or archived view, most recently edited first.</summary>
    public static NoteItem[] View(IEnumerable<NoteItem> notes, bool archived, string search = "") =>
        notes
            .Where(n =>
                n.Archived == archived
                && (
                    search.Length == 0
                    || n.Text.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                )
            )
            .OrderByDescending(n => n.UpdatedAt)
            .ToArray();
}
