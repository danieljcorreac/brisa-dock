using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

internal sealed class NotesFeature(
    IDockSettings preferences,
    IDockPanels panels,
    IDockWork work,
    IDockTiles tiles,
    TimeProvider time
) : IDockWidget
{
    // Typing pause after which a draft is written to the settings.
    static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(500);

    // The picker gets a search box once a view holds more notes than this.
    const int SearchThreshold = 8;

    DockSettings settings => preferences.Settings;
    readonly NoteDraft draft = new();
    DispatcherTimer? saveTimer;
    string? selectedNoteId;
    bool showArchivedNotes;
    string noteSearch = "";

    // Archived in this panel visit and not yet undone; dropped when the panel is opened again.
    string? archivedUndoId;
    Action? tileUpdate;
    public string Id => WidgetIds.Notes;

    public void OpenPanel() => ShowNotes();

    public void Tick(DateTimeOffset now) => tileUpdate?.Invoke();

    public void Dispose()
    {
        saveTimer?.Stop();
        tileUpdate = null;
    }

    public void Deactivate() => tileUpdate = null;

    /// <summary>
    /// Writes a pending note edit into the settings without saving them; used by the synchronous
    /// checkpoints (closing Brisa, backups, updates), which save right after.
    /// </summary>
    public bool ApplyPendingEdit()
    {
        saveTimer?.Stop();
        if (!draft.ApplyTo(settings, time.GetLocalNow()))
            return false;
        notesChanged = true;
        return true;
    }

    /// <summary>Writes and saves a pending note edit, refreshing the tile.</summary>
    void FlushPendingEdit()
    {
        if (!ApplyPendingEdit())
            return;
        preferences.Save();
        work.RefreshWidget(WidgetIds.Notes);
    }

    public FrameworkElement BuildTile(Action openPanel)
    {
        var line = Ui.Stack(3);
        var value = Ui.Text("Notas", 12, bold: true);
        value.MaxLines = 1;
        value.MaxWidth = 108;
        value.TextTrimming = TextTrimming.CharacterEllipsis;
        value.TextAlignment = TextAlignment.Center;
        value.HorizontalAlignment = HorizontalAlignment.Center;
        var caption = Ui.Text("", 10, Ui.MutedColor);
        caption.TextAlignment = TextAlignment.Center;
        caption.HorizontalAlignment = HorizontalAlignment.Center;
        line.Children.Add(value);
        line.Children.Add(caption);
        var content = Ui.Stack(9, true);
        content.Children.Add(Ui.Glyph("", 22, Ui.Accent));
        content.Children.Add(line);
        var definition = MetricTiles.Definition(WidgetIds.Notes);
        var tile = tiles.Tile(content, "Mis notas", openPanel, definition.Width);
        var description = new TileDescription(tile);
        // The tile reads the notes only when they changed, not on every tick.
        (List<NoteItem> List, int Count)? shown = null;
        void UpdateNotes()
        {
            var notes = settings.Notes;
            if (
                shown is { } last
                && ReferenceEquals(last.List, notes)
                && last.Count == notes.Count
                && !notesChanged
            )
                return;
            notesChanged = false;
            shown = (notes, notes.Count);
            var active = NoteEditing.View(notes, archived: false);
            string title = active.FirstOrDefault() is NoteItem latest
                ? CoreText.NoteTitle(latest.Text)
                : "Nueva nota";
            string count = active.Length == 1 ? "1 NOTA" : $"{active.Length} NOTAS";
            if (value.Text != title)
                value.Text = title;
            if (caption.Text != count)
                caption.Text = count;
            description.Set(
                active.Length == 0
                    ? "Sin notas"
                    : $"{Ui.Count(active.Length, "nota", "notas")}, la última: {title}"
            );
        }
        tileUpdate = UpdateNotes;
        return tile;
    }

    // Set by every change made from the panel, so the tile refreshes on its next tick.
    bool notesChanged = true;

    void Changed()
    {
        notesChanged = true;
        preferences.Save();
        work.RefreshWidget(WidgetIds.Notes);
    }

    public void ShowNotes()
    {
        bool fresh = !panels.IsPageVisible(PageIds.Notes);
        if (fresh)
        {
            // A fresh visit: earlier undo offers and searches no longer apply.
            archivedUndoId = null;
            noteSearch = "";
        }
        FlushPendingEdit();
        if (saveTimer == null)
        {
            saveTimer = new DispatcherTimer { Interval = SaveDelay };
            saveTimer.Tick += (_, _) =>
            {
                saveTimer.Stop();
                FlushPendingEdit();
            };
        }
        var now = time.GetLocalNow();
        var body = Ui.Stack(10);
        var top = new Grid { ColumnSpacing = 8 };
        top.ColumnDefinitions.Add(new());
        top.ColumnDefinitions.Add(new());
        Control? focusAfterRebuild = null;
        var create = Ui.Button("+ Nueva", "Crear nueva nota", () =>
        {
            FlushPendingEdit();
            string? id = NoteEditing.ReuseOrCreate(
                settings.Notes,
                Guid.NewGuid().ToString("N"),
                time.GetLocalNow()
            );
            if (id == null)
            {
                panels.ShowMessage(
                    "Notas",
                    "Hay un límite de 100 notas, incluidas las archivadas. Elimina alguna nota archivada para crear otra."
                );
                return;
            }
            selectedNoteId = id;
            showArchivedNotes = false;
            noteSearch = "";
            Changed();
            ShowNotes();
        });
        top.Children.Add(create);
        int archivedCount = settings.Notes.Count(n => n.Archived);
        var toggleView = Ui.Button(
            showArchivedNotes ? "Ver activas"
                : archivedCount > 0 ? $"Archivadas ({archivedCount})"
                : "Archivadas",
            showArchivedNotes ? "Ver notas activas" : $"Ver notas archivadas, {archivedCount}",
            () =>
            {
                FlushPendingEdit();
                showArchivedNotes = !showArchivedNotes;
                selectedNoteId = null;
                noteSearch = "";
                ShowNotes(focusView: true);
            }
        );
        Grid.SetColumn(toggleView, 1);
        top.Children.Add(toggleView);
        body.Children.Add(top);

        if (archivedUndoId != null && settings.Notes.Any(n => n.Id == archivedUndoId && n.Archived))
        {
            var undoRow = new Grid { ColumnSpacing = 10 };
            undoRow.ColumnDefinitions.Add(new());
            undoRow.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            undoRow.Children.Add(Ui.Text("Nota archivada.", 12, Ui.MutedColor));
            var undo = Ui.Button("Deshacer", "Deshacer archivar nota", () =>
            {
                if (archivedUndoId is { } id && NoteEditing.SetArchived(settings.Notes, id, false))
                {
                    selectedNoteId = id;
                    showArchivedNotes = false;
                    Changed();
                }
                archivedUndoId = null;
                ShowNotes();
            });
            undo.Padding = new Thickness(12, 6, 12, 6);
            Grid.SetColumn(undo, 1);
            undoRow.Children.Add(undo);
            body.Children.Add(Ui.Card(undoRow, 10));
            focusAfterRebuild ??= pendingUndoFocus ? undo : null;
        }
        pendingUndoFocus = false;

        var all = NoteEditing.View(settings.Notes, showArchivedNotes);
        TextBox? search = null;
        if (all.Length > SearchThreshold)
        {
            search = new TextBox
            {
                PlaceholderText = "Buscar en las notas",
                Text = noteSearch,
                MaxLength = 100,
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(search, "Buscar notas");
            body.Children.Add(search);
        }
        var visible = NoteEditing.View(settings.Notes, showArchivedNotes, noteSearch);
        var selected = visible.FirstOrDefault(n => n.Id == selectedNoteId)
            ?? visible.FirstOrDefault();
        selectedNoteId = selected?.Id;

        string Label(NoteItem note) =>
            CoreText.NoteTitle(note.Text, 34)
            + " · "
            + CoreText.Age(note.UpdatedAt, now, Ui.Spanish);

        var picker = new ComboBox
        {
            Header = showArchivedNotes ? "Notas archivadas" : "Tus notas",
            ItemsSource = visible.Select(Label).ToArray(),
            SelectedIndex = Array.IndexOf(visible, selected),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MaxDropDownHeight = 280,
            Visibility = visible.Length > 0 ? Visibility.Visible : Visibility.Collapsed,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
            picker,
            showArchivedNotes ? "Notas archivadas" : "Tus notas"
        );
        body.Children.Add(picker);

        var empty = Ui.Text(
            noteSearch.Length > 0 ? "Ninguna nota coincide con la búsqueda."
                : showArchivedNotes ? "No tienes notas archivadas."
                : "Crea una nota para guardar una idea.",
            14,
            Ui.MutedColor
        );
        body.Children.Add(empty);

        bool replacing = false;
        var text = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 220,
            MaxHeight = 340,
            MaxLength = NoteEditing.MaxLength,
            PlaceholderText = "Una idea para después…",
            CornerRadius = new CornerRadius(12),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(text, "Contenido de la nota");
        ScrollViewer.SetVerticalScrollBarVisibility(text, ScrollBarVisibility.Auto);
        body.Children.Add(text);
        var counter = Ui.Status(11, Ui.MutedColor);
        counter.HorizontalAlignment = HorizontalAlignment.Right;
        body.Children.Add(counter);

        // Assigned below; the confirmation and the delete button refer to each other.
        Button delete = null!,
            cancelDelete = null!;
        Border confirmCard = null!;
        var actions = new Grid { ColumnSpacing = 8 };
        actions.ColumnDefinitions.Add(new());
        actions.ColumnDefinitions.Add(new());
        var archive = Ui.Button("Archivar nota", "Archivar nota", ToggleArchived);
        actions.Children.Add(archive);
        delete = Ui.Button("Eliminar", "Eliminar nota definitivamente", () => ConfirmDelete(true));
        Grid.SetColumn(delete, 1);
        actions.Children.Add(delete);
        body.Children.Add(actions);

        // Inline confirmation for the only irreversible action on this page.
        var confirm = Ui.Stack(8);
        confirm.Children.Add(
            Ui.Text("¿Eliminar esta nota para siempre? No se puede deshacer.", 12, Ui.TextColor)
        );
        var confirmButtons = new Grid { ColumnSpacing = 8 };
        confirmButtons.ColumnDefinitions.Add(new());
        confirmButtons.ColumnDefinitions.Add(new());
        var confirmDelete = Ui.Button("Eliminar", "Confirmar eliminar nota", DeleteSelected);
        if (confirmDelete.Content is TextBlock confirmLabel)
            confirmLabel.Foreground = Ui.TextBrush(Ui.ValidationInk);
        confirmButtons.Children.Add(confirmDelete);
        cancelDelete = Ui.Button("Cancelar", "Cancelar eliminar nota", () => ConfirmDelete(false));
        Grid.SetColumn(cancelDelete, 1);
        confirmButtons.Children.Add(cancelDelete);
        confirm.Children.Add(confirmButtons);
        confirmCard = Ui.Card(confirm, 12);
        confirmCard.Visibility = Visibility.Collapsed;
        body.Children.Add(confirmCard);

        body.Children.Add(
            Ui.Text(
                showArchivedNotes
                    ? "Las notas archivadas se pueden restaurar. Eliminar una nota archivada la borra de forma permanente."
                    : "Se guarda automáticamente en este equipo. Las notas archivadas se pueden restaurar.",
                11,
                Ui.MutedColor
            )
        );

        void ConfirmDelete(bool show)
        {
            confirmCard.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            Ui.FocusSoon(show ? cancelDelete : delete);
        }

        void DeleteSelected()
        {
            if (selectedNoteId is { } id && NoteEditing.DeleteArchived(settings, id))
            {
                selectedNoteId = null;
                Changed();
            }
            ShowNotes(focusView: true);
        }

        void ToggleArchived()
        {
            FlushPendingEdit();
            if (selectedNoteId is not { } id)
                return;
            bool archiving = !showArchivedNotes;
            if (!NoteEditing.SetArchived(settings.Notes, id, archiving))
                return;
            archivedUndoId = archiving ? id : null;
            pendingUndoFocus = archiving;
            if (!archiving)
            {
                // Restoring shows the note where it now lives.
                showArchivedNotes = false;
                selectedNoteId = id;
            }
            else
                selectedNoteId = null;
            Changed();
            ShowNotes();
        }

        void Show(NoteItem? note, bool animate)
        {
            selectedNoteId = note?.Id;
            bool has = note != null;
            text.Visibility = archive.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
            empty.Visibility = has ? Visibility.Collapsed : Visibility.Visible;
            delete.Visibility =
                has && showArchivedNotes ? Visibility.Visible : Visibility.Collapsed;
            Grid.SetColumnSpan(archive, showArchivedNotes ? 1 : 2);
            confirmCard.Visibility = Visibility.Collapsed;
            if (archive.Content is TextBlock archiveLabel)
                archiveLabel.Text = showArchivedNotes ? "Restaurar nota" : "Archivar nota";
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
                archive,
                showArchivedNotes ? "Restaurar nota" : "Archivar nota"
            );
            ToolTipService.SetToolTip(archive, null);
            if (note == null)
                return;
            replacing = true;
            text.Text = NoteText.Normalize(note.Text);
            replacing = false;
            text.IsReadOnly = note.Archived;
            text.SelectionStart = text.Text.Length;
            UpdateCounter();
            if (animate)
                Ui.Enter(text, 4);
        }

        void UpdateCounter()
        {
            int length = text.Text.Length;
            counter.Text =
                length >= NoteEditing.MaxLength - 1000
                    ? $"{length.ToString("N0", Ui.Spanish)} / {NoteEditing.MaxLength.ToString("N0", Ui.Spanish)}"
                    : "";
        }

        text.TextChanged += (_, _) =>
        {
            if (replacing || selectedNoteId is not { } id || text.IsReadOnly)
                return;
            draft.Edit(id, text.Text);
            saveTimer.Stop();
            saveTimer.Start();
            UpdateCounter();
        };
        picker.SelectionChanged += (_, _) =>
        {
            if (replacing || picker.SelectedIndex < 0 || picker.SelectedIndex >= visible.Length)
                return;
            var next = visible[picker.SelectedIndex];
            if (next.Id == selectedNoteId)
                return;
            FlushPendingEdit();
            // The settings may have changed with the flush; show the stored text.
            Show(settings.Notes.FirstOrDefault(n => n.Id == next.Id) ?? next, animate: true);
        };
        if (search != null)
            search.TextChanged += (_, _) =>
            {
                if (noteSearch == search.Text)
                    return;
                FlushPendingEdit();
                noteSearch = search.Text;
                visible = NoteEditing.View(settings.Notes, showArchivedNotes, noteSearch);
                var keep = visible.FirstOrDefault(n => n.Id == selectedNoteId)
                    ?? visible.FirstOrDefault();
                replacing = true;
                picker.ItemsSource = visible.Select(Label).ToArray();
                picker.SelectedIndex = Array.IndexOf(visible, keep);
                picker.Visibility = visible.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                replacing = false;
                empty.Text = visible.Length > 0 ? "" : "Ninguna nota coincide con la búsqueda.";
                if (keep?.Id != selectedNoteId)
                    Show(keep, animate: keep != null);
                else if (keep == null)
                    Show(null, animate: false);
            };
        Show(selected, animate: false);

        Control initial = selected is { Archived: false }
            ? text
            : search ?? (Control)(showArchivedNotes ? toggleView : create);
        if (focusView)
            focusAfterRebuild ??= toggleView;
        focusAfterRebuild ??= initial;
        focusView = false;
        rebuilding = !fresh;
        try
        {
            panels.ShowLivePage(
                new(
                    PageIds.Notes,
                    "Para después",
                    "TU COLECCIÓN DE NOTAS",
                    body,
                    () => { },
                    Release: ReleasePage,
                    InitialFocus: initial
                )
            );
        }
        finally
        {
            rebuilding = false;
        }
        // Rebuilds within an open panel do not get the initial focus; place it explicitly.
        if (!fresh)
            Ui.FocusSoon(focusAfterRebuild);
    }

    // True while the open notes page replaces itself, so its release keeps the selected note.
    bool rebuilding;

    bool focusView;
    bool pendingUndoFocus;

    void ShowNotes(bool focusView)
    {
        this.focusView = focusView;
        ShowNotes();
    }

    // Leaving the page (dismissal or another page): save the draft and drop empty notes.
    void ReleasePage()
    {
        // While closing, the final checkpoint has already written any draft and saves are over.
        if (work.Closing)
            return;
        bool changed = ApplyPendingEdit();
        changed |= NoteEditing.DiscardEmpty(settings, rebuilding ? selectedNoteId : null);
        if (changed)
            Changed();
    }
}
