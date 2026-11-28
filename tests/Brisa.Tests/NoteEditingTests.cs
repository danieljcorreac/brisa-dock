using Brisa.Core;
using Brisa.WinUI;
using Xunit;

namespace Brisa.Tests;

public sealed class NoteEditingTests
{
    static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.FromHours(1));

    static DockSettings WithNotes(params NoteItem[] notes) => new() { Notes = [.. notes] };

    [Fact]
    public void Long_titles_end_with_an_ellipsis_within_the_limit()
    {
        string title = NoteText.Title(new string('a', 100));

        Assert.Equal(NoteText.TitleLength, title.Length);
        Assert.EndsWith("…", title);
    }

    [Fact]
    public void Title_cut_never_splits_an_emoji()
    {
        // 58 letters, then emojis that each take two UTF-16 code units.
        string title = NoteText.Title(new string('a', 58) + "😀😀😀😀");

        Assert.Equal(new string('a', 58) + "😀…", title);
    }

    [Fact]
    public void Titles_at_the_limit_are_not_cut() =>
        Assert.Equal(new string('a', 60), NoteText.Title(new string('a', 60)));

    [Fact]
    public void A_draft_is_written_once_with_normalized_line_endings()
    {
        var settings = WithNotes(new NoteItem("one", "old", Now.AddHours(-1)));
        var draft = new NoteDraft();
        draft.Edit("one", "first\r\nsecond");

        Assert.True(draft.ApplyTo(settings, Now));
        Assert.Equal("first\nsecond", settings.Notes[0].Text);
        Assert.Equal(Now, settings.Notes[0].UpdatedAt);
        Assert.Equal("first\nsecond", settings.Note);
        Assert.False(draft.Pending);
        Assert.False(draft.ApplyTo(settings, Now.AddMinutes(1)));
    }

    [Fact]
    public void Only_the_latest_draft_text_is_kept()
    {
        var settings = WithNotes(new NoteItem("one", "", Now));
        var draft = new NoteDraft();
        draft.Edit("one", "a");
        draft.Edit("one", "ab");
        draft.Edit("one", "abc");

        draft.ApplyTo(settings, Now);

        Assert.Equal("abc", settings.Notes[0].Text);
    }

    [Fact]
    public void An_unchanged_draft_does_not_touch_the_note()
    {
        var settings = WithNotes(new NoteItem("one", "same", Now.AddDays(-1)));
        var draft = new NoteDraft();
        draft.Edit("one", "same");

        Assert.False(draft.ApplyTo(settings, Now));
        Assert.Equal(Now.AddDays(-1), settings.Notes[0].UpdatedAt);
    }

    [Fact]
    public void A_draft_for_a_removed_note_is_dropped()
    {
        var settings = WithNotes(new NoteItem("other", "kept", Now));
        var draft = new NoteDraft();
        draft.Edit("gone", "text");

        Assert.False(draft.ApplyTo(settings, Now));
        Assert.Equal("kept", settings.Notes.Single().Text);
        Assert.False(draft.Pending);
    }

    [Fact]
    public void New_note_reuses_an_existing_empty_note()
    {
        var notes = new List<NoteItem>
        {
            new NoteItem("full", "text", Now),
            new NoteItem("blank", "  \n", Now),
        };

        Assert.Equal("blank", NoteEditing.ReuseOrCreate(notes, "new", Now));
        Assert.Equal(2, notes.Count);
    }

    [Fact]
    public void New_note_is_added_when_none_is_empty()
    {
        var notes = new List<NoteItem> { new NoteItem("full", "text", Now) };

        Assert.Equal("new", NoteEditing.ReuseOrCreate(notes, "new", Now));
        Assert.Equal("new", notes[^1].Id);
    }

    [Fact]
    public void An_archived_empty_note_is_not_reused()
    {
        var notes = new List<NoteItem> { new NoteItem("blank", "", Now, Archived: true) };

        Assert.Equal("new", NoteEditing.ReuseOrCreate(notes, "new", Now));
    }

    [Fact]
    public void New_note_is_refused_at_capacity()
    {
        var notes = Enumerable
            .Range(0, NoteEditing.Capacity)
            .Select(i => new NoteItem($"n{i}", "text", Now))
            .ToList();

        Assert.Null(NoteEditing.ReuseOrCreate(notes, "new", Now));
        Assert.Equal(NoteEditing.Capacity, notes.Count);
    }

    [Fact]
    public void Empty_notes_are_discarded_except_the_open_one()
    {
        var settings = WithNotes(
            new NoteItem("open", "", Now),
            new NoteItem("blank", " ", Now),
            new NoteItem("full", "text", Now),
            new NoteItem("archived-blank", "", Now, Archived: true)
        );

        Assert.True(NoteEditing.DiscardEmpty(settings, "open"));
        Assert.Equal(["open", "full", "archived-blank"], settings.Notes.Select(n => n.Id));
    }

    [Fact]
    public void Discarding_the_last_empty_note_does_not_restore_the_legacy_note()
    {
        var settings = WithNotes(new NoteItem("blank", "  ", Now));
        settings.Note = "  ";

        NoteEditing.DiscardEmpty(settings, null);
        settings.Normalize();

        Assert.Empty(settings.Notes);
    }

    [Fact]
    public void Only_archived_notes_can_be_deleted()
    {
        var settings = WithNotes(new NoteItem("active", "text", Now));

        Assert.False(NoteEditing.DeleteArchived(settings, "active"));
        Assert.Single(settings.Notes);
    }

    [Fact]
    public void Deleting_the_last_note_does_not_migrate_the_legacy_copy_back()
    {
        var settings = WithNotes(new NoteItem("old", "legacy text", Now, Archived: true));
        settings.Note = "legacy text";

        Assert.True(NoteEditing.DeleteArchived(settings, "old"));
        settings.Normalize();

        Assert.Empty(settings.Notes);
    }

    [Fact]
    public void Deleting_one_archived_note_keeps_the_others()
    {
        var settings = WithNotes(
            new NoteItem("gone", "a", Now, Archived: true),
            new NoteItem("kept", "b", Now, Archived: true)
        );

        NoteEditing.DeleteArchived(settings, "gone");

        Assert.Equal("kept", settings.Notes.Single().Id);
    }

    [Fact]
    public void Archiving_and_restoring_keep_the_text()
    {
        var notes = new List<NoteItem> { new NoteItem("one", "text", Now) };

        Assert.True(NoteEditing.SetArchived(notes, "one", true));
        Assert.True(NoteEditing.SetArchived(notes, "one", false));
        Assert.Equal(new NoteItem("one", "text", Now), notes.Single());
    }

    [Fact]
    public void View_filters_by_archive_state_and_search_newest_first()
    {
        var notes = new[]
        {
            new NoteItem("old", "Compra pan", Now.AddDays(-2)),
            new NoteItem("new", "Comprar leche", Now),
            new NoteItem("other", "Llamar", Now.AddDays(-1)),
            new NoteItem("archived", "Compra antigua", Now, Archived: true),
        };

        Assert.Equal(["new", "old"], NoteEditing.View(notes, false, "compra").Select(n => n.Id));
    }

    [Theory]
    [InlineData(0, "ahora")]
    [InlineData(5, "hace 5 min")]
    [InlineData(120, "hace 2 h")]
    [InlineData(60 * 24, "ayer")]
    [InlineData(60 * 24 * 3, "hace 3 días")]
    [InlineData(60 * 24 * 20, "8 nov")]
    public void Note_age_reads_naturally(int minutesAgo, string expected) =>
        Assert.Equal(
            expected,
            CoreText.Age(
                Now.AddMinutes(-minutesAgo),
                Now,
                System.Globalization.CultureInfo.GetCultureInfo("es-ES")
            )
        );
}
