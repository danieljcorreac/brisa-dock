using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Brisa.WinUI;

/// <summary>
/// The notes widget. Its panel has two levels inside one page: the list of notes (with the
/// archived view) and the editor of one note. Switching levels rebuilds the page so the panel
/// height follows its content; edits are debounced into one draft that is written on every
/// checkpoint, so no level change, dismissal or exit loses text.
/// </summary>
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

    // The list gets a search box once a view holds more notes than this.
    const int SearchThreshold = 8;

    // Horizontal offset of the content slide between the list and the editor.
    const double SlideOffset = 24;

    DockSettings settings => preferences.Settings;
    readonly NoteDraft draft = new();
    DispatcherTimer? saveTimer;
    Action? tileUpdate;

    // Panel state. The editor shows editingId, or a new note that is created on the first
    // keystroke (so opening an empty editor never writes the settings).
    bool editing;
    string? editingId;
    bool createdInEditor;
    bool showArchivedNotes;
    string noteSearch = "";

    // Archived in this panel visit and not yet undone; dropped when the panel is opened again.
    string? archivedUndoId;

    // Archived note waiting for the delete confirmation.
    string? confirmDeleteId;

    // What the next rebuild focuses, animates or slides.
    string? focusRowId;
    string? enterRowId;
    bool focusUndo;
    bool focusViewSwitch;
    int slide;

    // True while the open notes page replaces itself, so its release keeps the edited note.
    bool rebuilding;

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

    static Button IconButton(string glyph, string name, Action action)
    {
        var button = Ui.Button(Ui.Glyph(glyph, 14, Ui.MutedColor), name, action);
        button.Width = 36;
        button.Height = 36;
        button.Padding = new Thickness(0);
        button.HorizontalAlignment = HorizontalAlignment.Center;
        button.VerticalAlignment = VerticalAlignment.Center;
        button.Background = Ui.Brush("#00000000");
        button.BorderBrush = Ui.Brush("#00000000");
        return button;
    }

    NoteItem? Find(string? id) =>
        id == null ? null : settings.Notes.FirstOrDefault(n => n.Id == id);

    public void ShowNotes()
    {
        bool fresh = !panels.IsPageVisible(PageIds.Notes);
        FlushPendingEdit();
        if (fresh)
        {
            // A fresh visit starts on the list, or straight in a new note when there is none.
            archivedUndoId = null;
            confirmDeleteId = null;
            noteSearch = "";
            showArchivedNotes = false;
            focusRowId = enterRowId = null;
            focusUndo = focusViewSwitch = false;
            slide = 0;
            bool anyNote = settings.Notes.Any(n => !n.Archived && !NoteEditing.IsEmpty(n));
            editing = !anyNote && NoteEditing.CanCreate(settings.Notes);
            editingId = editing ? NoteEditing.ReusableEmpty(settings.Notes) : null;
            createdInEditor = false;
        }
        if (saveTimer == null)
        {
            saveTimer = new DispatcherTimer { Interval = SaveDelay };
            saveTimer.Tick += (_, _) =>
            {
                saveTimer.Stop();
                FlushPendingEdit();
            };
        }
        // An edited note that disappeared (deleted elsewhere, restored backup) closes the editor.
        if (editing && editingId != null && Find(editingId) == null)
        {
            editing = false;
            editingId = null;
        }

        var host = new Grid();
        var (content, initial, focus) = editing ? BuildEditor() : BuildList();
        host.Children.Add(content);
        var page = new LiveDockPage(
            PageIds.Notes,
            "Para después",
            editing ? "NOTA" : "TU COLECCIÓN DE NOTAS",
            host,
            () => { },
            Release: ReleasePage,
            InitialFocus: initial
        );
        // The list grows or shrinks in place while searching; the editor keeps its height.
        if (!editing)
            LivePageLayout.FollowHeight(panels, page, host);
        rebuilding = !fresh;
        try
        {
            panels.ShowLivePage(page);
        }
        finally
        {
            rebuilding = false;
        }
        // The content slides in the direction of travel: forward into a note, back to the list.
        if (!fresh && slide != 0)
            Ui.Slide(content, slide * SlideOffset, 0, 150);
        slide = 0;
        // Rebuilds within an open panel do not get the initial focus; place it explicitly.
        if (!fresh)
            Ui.FocusSoon(focus ?? initial);
    }

    // ----- List -----------------------------------------------------------------------------

    (FrameworkElement Content, Control Initial, Control? Focus) BuildList()
    {
        var now = time.GetLocalNow();
        var body = Ui.Stack(10);
        Control? focus = null;

        var all = NoteEditing.View(settings.Notes, showArchivedNotes);
        int archivedCount = settings.Notes.Count(n => n.Archived);
        bool emptyActive = !showArchivedNotes && all.Length == 0;

        var create = Ui.Button(NewNoteLabel(), "Nueva nota", NewNote, accent: true);
        if (!emptyActive)
            body.Children.Add(create);

        // "Notas / Archivadas" switch: two buttons, the selected one outlined.
        var views = new Grid { ColumnSpacing = 8 };
        views.ColumnDefinitions.Add(new());
        views.ColumnDefinitions.Add(new());
        Button ViewButton(string label, string name, bool archived)
        {
            bool selected = showArchivedNotes == archived;
            var button = Ui.Button(label, name + (selected ? ", seleccionado" : ""), () =>
            {
                if (showArchivedNotes == archived)
                    return;
                FlushPendingEdit();
                showArchivedNotes = archived;
                noteSearch = "";
                confirmDeleteId = null;
                focusViewSwitch = true;
                ShowNotes();
            });
            button.Padding = new Thickness(12, 8, 12, 8);
            ToolTipService.SetToolTip(button, null);
            if (selected)
            {
                button.BorderThickness = new Thickness(2);
                button.BorderBrush = Ui.SelectedOutline(Ui.Palette.EditingAccent);
                if (button.Content is TextBlock text)
                    text.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
            }
            return button;
        }
        var activeView = ViewButton("Notas", "Notas activas", archived: false);
        var archivedView = ViewButton(
            archivedCount > 0 ? $"Archivadas ({archivedCount})" : "Archivadas",
            archivedCount > 0 ? $"Notas archivadas, {archivedCount}" : "Notas archivadas",
            archived: true
        );
        Grid.SetColumn(archivedView, 1);
        views.Children.Add(activeView);
        views.Children.Add(archivedView);
        if (focusViewSwitch)
            focus = showArchivedNotes ? archivedView : activeView;
        focusViewSwitch = false;

        // Undo for the last archive of this visit.
        if (archivedUndoId != null && Find(archivedUndoId) is { Archived: true } archived)
        {
            var undoRow = new Grid { ColumnSpacing = 10 };
            undoRow.ColumnDefinitions.Add(new());
            undoRow.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            undoRow.Children.Add(Ui.Text("Nota archivada.", 12, Ui.MutedColor));
            var undo = Ui.Button("Deshacer", "Deshacer archivar nota", () =>
            {
                if (archivedUndoId is { } id && NoteEditing.SetArchived(settings.Notes, id, false))
                {
                    showArchivedNotes = false;
                    focusRowId = enterRowId = id;
                    Changed();
                }
                archivedUndoId = null;
                ShowNotes();
            });
            undo.Padding = new Thickness(12, 6, 12, 6);
            AutomationProperties.SetHelpText(undo, CoreText.NoteTitle(archived.Text));
            Grid.SetColumn(undo, 1);
            undoRow.Children.Add(undo);
            body.Children.Add(Ui.Card(undoRow, 10));
            if (focusUndo)
                focus = undo;
        }
        focusUndo = false;

        // Inline confirmation for the only irreversible action of the panel.
        if (showArchivedNotes && Find(confirmDeleteId) is { Archived: true } doomed)
        {
            var confirm = Ui.Stack(8);
            confirm.Children.Add(
                Ui.Text(
                    $"¿Eliminar «{CoreText.NoteTitle(doomed.Text, 40)}» para siempre? No se puede deshacer.",
                    12,
                    Ui.TextColor
                )
            );
            var buttons = new Grid { ColumnSpacing = 8 };
            buttons.ColumnDefinitions.Add(new());
            buttons.ColumnDefinitions.Add(new());
            var delete = Ui.Button("Eliminar", "Confirmar eliminar nota", () =>
                DeleteArchived(doomed.Id)
            );
            if (delete.Content is TextBlock deleteLabel)
                deleteLabel.Foreground = Ui.TextBrush(Ui.ValidationInk);
            buttons.Children.Add(delete);
            var cancel = Ui.Button("Cancelar", "Cancelar eliminar nota", () =>
            {
                confirmDeleteId = null;
                focusRowId = doomed.Id;
                ShowNotes();
            });
            Grid.SetColumn(cancel, 1);
            buttons.Children.Add(cancel);
            confirm.Children.Add(buttons);
            body.Children.Add(Ui.Card(confirm, 12));
            focus = cancel;
        }
        else
            confirmDeleteId = null;

        body.Children.Add(views);

        TextBox? search = null;
        if (all.Length > SearchThreshold)
        {
            search = new TextBox
            {
                PlaceholderText = "Buscar en las notas",
                Text = noteSearch,
                MaxLength = 100,
            };
            AutomationProperties.SetName(search, "Buscar notas");
            body.Children.Add(search);
        }

        var rows = Ui.Stack(6);
        var list = new ScrollViewer
        {
            Content = rows,
            MaxHeight = 380,
            HorizontalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        AutomationProperties.SetName(list, showArchivedNotes ? "Notas archivadas" : "Tus notas");
        body.Children.Add(list);
        var noMatch = Ui.Status(13, Ui.MutedColor);
        body.Children.Add(noMatch);

        // Row buttons in display order, for arrow-key navigation and focus after rebuilds.
        var rowButtons = new List<(string Id, Button Button)>();
        Control? rowFocus = null;
        void FillRows()
        {
            rows.Children.Clear();
            rowButtons.Clear();
            var visible = NoteEditing.View(settings.Notes, showArchivedNotes, noteSearch);
            foreach (var note in visible)
            {
                var (row, button) = Row(note, visible, now);
                rows.Children.Add(row);
                rowButtons.Add((note.Id, button));
                if (note.Id == focusRowId)
                    rowFocus = button;
                if (note.Id == enterRowId)
                    Ui.Enter(row);
            }
            list.Visibility = visible.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            noMatch.Text =
                visible.Length > 0 ? ""
                : noteSearch.Length > 0 ? "Ninguna nota coincide con la búsqueda."
                : showArchivedNotes ? "No tienes notas archivadas."
                : "";
        }
        FillRows();
        focusRowId = enterRowId = null;

        rows.KeyDown += (_, e) =>
        {
            if (e.Key is not (VirtualKey.Up or VirtualKey.Down) || body.XamlRoot is not { } root)
                return;
            var focused = FocusManager.GetFocusedElement(root) as DependencyObject;
            int index = -1;
            for (int i = 0; i < rows.Children.Count && index < 0; i++)
                if (Contains(rows.Children[i], focused))
                    index = i;
            if (index < 0)
                return;
            int next = index + (e.Key == VirtualKey.Up ? -1 : 1);
            if (next < 0 || next >= rowButtons.Count)
                return;
            e.Handled = true;
            rowButtons[next].Button.Focus(FocusState.Keyboard);
            rowButtons[next].Button.StartBringIntoView();
        };

        if (search != null)
            search.TextChanged += (_, _) =>
            {
                if (noteSearch == search.Text)
                    return;
                noteSearch = search.Text;
                FillRows();
            };

        if (emptyActive)
        {
            var empty = Ui.Stack(10);
            var glyph = Ui.Glyph("", 26, Ui.Accent);
            glyph.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Children.Add(glyph);
            var title = Ui.Text("Todavía no tienes notas", 15, bold: true);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Children.Add(title);
            var hint = Ui.Text(
                "Guarda una idea, una lista o algo que no quieras olvidar.",
                12,
                Ui.MutedColor
            );
            hint.TextAlignment = TextAlignment.Center;
            empty.Children.Add(hint);
            empty.Children.Add(create);
            body.Children.Insert(body.Children.IndexOf(views) + 1, Ui.Card(empty, 18));
        }

        body.Children.Add(
            Ui.Text(
                showArchivedNotes
                    ? "Las notas archivadas se pueden restaurar. Eliminar una nota archivada la borra de forma permanente."
                    : "Se guarda automáticamente en este equipo. Las notas archivadas se pueden restaurar.",
                11,
                Ui.MutedColor
            )
        );

        Control initial = (Control?)search
            ?? (rowButtons.Count > 0 ? rowButtons[0].Button : null)
            ?? (emptyActive ? create : activeView);
        return (body, initial, focus ?? rowFocus);
    }

    static bool Contains(UIElement row, DependencyObject? element)
    {
        for (
            var current = element;
            current != null;
            current = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(current)
        )
            if (ReferenceEquals(current, row))
                return true;
        return false;
    }

    static object NewNoteLabel()
    {
        var label = Ui.Stack(8, true);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.Children.Add(Ui.Glyph("", 14, Ui.Palette.HighlightText));
        var text = Ui.Text("Nueva nota", 13, Ui.Palette.HighlightText, bold: true);
        text.Foreground = Ui.HighlightTextBrush();
        label.Children.Add(text);
        if (label.Children[0] is FontIcon icon)
            icon.Foreground = Ui.HighlightTextBrush();
        return label;
    }

    (FrameworkElement Row, Button Button) Row(
        NoteItem note,
        IReadOnlyList<NoteItem> view,
        DateTimeOffset now
    )
    {
        var text = Ui.Stack(2);
        var title = Ui.Text(CoreText.NoteTitle(note.Text), 13, bold: true);
        title.TextWrapping = TextWrapping.NoWrap;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        text.Children.Add(title);
        string previewText = NoteText.Preview(note.Text);
        if (previewText.Length > 0)
        {
            var preview = Ui.Text(previewText, 12, Ui.MutedColor);
            preview.TextWrapping = TextWrapping.NoWrap;
            preview.TextTrimming = TextTrimming.CharacterEllipsis;
            text.Children.Add(preview);
        }
        text.Children.Add(
            Ui.Text(CoreText.Age(note.UpdatedAt, now, Ui.Spanish), 11, Ui.MutedColor)
        );
        var open = Ui.Button(
            text,
            CoreText.NoteRowName(note.Text, note.UpdatedAt, now, Ui.Spanish),
            () => OpenNote(note.Id)
        );
        open.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        open.Padding = new Thickness(12, 9, 12, 9);
        ToolTipService.SetToolTip(open, null);
        if (previewText.Length > 0)
            AutomationProperties.SetHelpText(open, previewText);

        string name = CoreText.NoteTitle(note.Text);
        var more = IconButton("", "Más acciones para " + name, () => { });
        var menu = new MenuFlyout();
        // The chosen action rebuilds the page, so it runs once the menu has closed and handed
        // focus back to the panel; rebuilding under an open menu would deactivate the panel.
        Action? chosen = null;
        menu.Closed += (_, _) =>
        {
            var action = chosen;
            chosen = null;
            if (action != null)
                ((App)Application.Current).RunUiAction(action);
        };
        void Entry(string label, string glyph, Action action)
        {
            var entry = new MenuFlyoutItem { Text = label, Icon = Ui.Glyph(glyph, 14) };
            entry.Click += (_, _) => chosen = action;
            menu.Items.Add(entry);
        }
        if (note.Archived)
        {
            Entry("Restaurar", "", () => Restore(note.Id, view));
            Entry("Eliminar definitivamente", "", () =>
            {
                confirmDeleteId = note.Id;
                ShowNotes();
            });
        }
        else
            Entry("Archivar", "", () => Archive(note.Id));
        more.Flyout = menu;
        open.ContextFlyout = menu;

        var row = new Grid { ColumnSpacing = 4 };
        row.ColumnDefinitions.Add(new());
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.Children.Add(open);
        Grid.SetColumn(more, 1);
        row.Children.Add(more);
        return (row, open);
    }

    void NewNote()
    {
        FlushPendingEdit();
        if (!NoteEditing.CanCreate(settings.Notes))
        {
            panels.ShowMessage(
                "Notas",
                "Hay un límite de 100 notas, incluidas las archivadas. Elimina alguna nota archivada para crear otra."
            );
            return;
        }
        editing = true;
        editingId = NoteEditing.ReusableEmpty(settings.Notes);
        createdInEditor = false;
        showArchivedNotes = false;
        noteSearch = "";
        confirmDeleteId = null;
        slide = 1;
        ShowNotes();
    }

    void OpenNote(string id)
    {
        FlushPendingEdit();
        if (Find(id) == null)
            return;
        editing = true;
        editingId = id;
        createdInEditor = false;
        confirmDeleteId = null;
        slide = 1;
        ShowNotes();
    }

    void Archive(string id)
    {
        FlushPendingEdit();
        if (!NoteEditing.SetArchived(settings.Notes, id, true))
            return;
        archivedUndoId = id;
        focusUndo = true;
        Changed();
        ShowNotes();
    }

    void Restore(string id, IReadOnlyList<NoteItem> view)
    {
        string? neighbor = NoteEditing.Neighbor(view, id);
        if (!NoteEditing.SetArchived(settings.Notes, id, false))
            return;
        if (archivedUndoId == id)
            archivedUndoId = null;
        focusRowId = neighbor;
        focusViewSwitch = neighbor == null;
        Changed();
        ShowNotes();
    }

    void DeleteArchived(string id)
    {
        string? neighbor = NoteEditing.Neighbor(NoteEditing.View(settings.Notes, true), id);
        confirmDeleteId = null;
        if (NoteEditing.DeleteArchived(settings, id))
        {
            if (archivedUndoId == id)
                archivedUndoId = null;
            Changed();
        }
        focusRowId = neighbor;
        focusViewSwitch = neighbor == null;
        ShowNotes();
    }

    // ----- Editor ---------------------------------------------------------------------------

    (FrameworkElement Content, Control Initial, Control? Focus) BuildEditor()
    {
        var note = Find(editingId);
        bool archived = note?.Archived == true;
        var body = Ui.Stack(10);

        var backLabel = Ui.Stack(8, true);
        backLabel.Children.Add(Ui.Glyph("", 13));
        backLabel.Children.Add(Ui.Text("Notas", 13, bold: true));
        var back = Ui.Button(backLabel, "Volver a las notas", GoBack);
        back.HorizontalAlignment = HorizontalAlignment.Left;
        back.Padding = new Thickness(12, 7, 14, 7);
        ToolTipService.SetToolTip(back, "Volver a las notas (Esc)");
        var top = new Grid { ColumnSpacing = 10 };
        top.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new());
        top.Children.Add(back);
        var where = Ui.Text(
            archived ? "Archivada · sólo lectura"
                : note == null ? "Nueva nota"
                : "Modificada " + CoreText.Age(note.UpdatedAt, time.GetLocalNow(), Ui.Spanish),
            11,
            Ui.MutedColor
        );
        where.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(where, 1);
        top.Children.Add(where);
        body.Children.Add(top);

        bool replacing = true;
        var text = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 300,
            MaxLength = NoteEditing.MaxLength,
            PlaceholderText = "Escribe aquí. La primera línea será el título.",
            CornerRadius = new CornerRadius(12),
            Text = NoteText.Normalize(note?.Text ?? ""),
            IsReadOnly = archived,
        };
        replacing = false;
        text.SelectionStart = text.Text.Length;
        AutomationProperties.SetName(text, "Contenido de la nota");
        ScrollViewer.SetVerticalScrollBarVisibility(text, ScrollBarVisibility.Auto);
        body.Children.Add(text);
        var counter = Ui.Status(11, Ui.MutedColor);
        counter.HorizontalAlignment = HorizontalAlignment.Right;
        body.Children.Add(counter);
        void UpdateCounter()
        {
            int length = text.Text.Length;
            string value =
                length >= NoteEditing.MaxLength - 1000
                    ? $"{length.ToString("N0", Ui.Spanish)} / {NoteEditing.MaxLength.ToString("N0", Ui.Spanish)}"
                    : "";
            if (counter.Text != value)
                counter.Text = value;
        }
        UpdateCounter();
        // Archiving needs something written; set below for active notes.
        Button? archiveButton = null;
        text.TextChanged += (_, _) =>
        {
            if (replacing || text.IsReadOnly)
                return;
            UpdateCounter();
            if (archiveButton != null)
            {
                bool any = !string.IsNullOrWhiteSpace(text.Text);
                if (archiveButton.IsEnabled != any)
                    archiveButton.IsEnabled = any;
            }
            if (editingId == null)
            {
                // The new note exists from its first character on.
                if (text.Text.Length == 0)
                    return;
                editingId = NoteEditing.ReuseOrCreate(
                    settings.Notes,
                    Guid.NewGuid().ToString("N"),
                    time.GetLocalNow()
                );
                createdInEditor = editingId != null;
                if (editingId == null)
                    return;
                notesChanged = true;
            }
            draft.Edit(editingId, text.Text);
            saveTimer!.Stop();
            saveTimer.Start();
        };

        Control? focus = null;
        if (archived && note != null)
        {
            var actions = new Grid { ColumnSpacing = 8 };
            actions.ColumnDefinitions.Add(new());
            actions.ColumnDefinitions.Add(new());
            var restore = Ui.Button("Restaurar nota", "Restaurar nota", () =>
            {
                if (!NoteEditing.SetArchived(settings.Notes, note.Id, false))
                    return;
                // The note now lives in the active list; keep editing it there.
                showArchivedNotes = false;
                Changed();
                ShowNotes();
            });
            actions.Children.Add(restore);
            Button delete = null!;
            Button cancel = null!;
            var confirmCard = new Border();
            delete = Ui.Button("Eliminar", "Eliminar nota definitivamente", () =>
            {
                confirmCard.Visibility = Visibility.Visible;
                Ui.FocusSoon(cancel);
            });
            Grid.SetColumn(delete, 1);
            actions.Children.Add(delete);
            body.Children.Add(actions);

            var confirm = Ui.Stack(8);
            confirm.Children.Add(
                Ui.Text("¿Eliminar esta nota para siempre? No se puede deshacer.", 12, Ui.TextColor)
            );
            var buttons = new Grid { ColumnSpacing = 8 };
            buttons.ColumnDefinitions.Add(new());
            buttons.ColumnDefinitions.Add(new());
            var confirmDelete = Ui.Button("Eliminar", "Confirmar eliminar nota", () =>
            {
                editing = false;
                editingId = null;
                slide = -1;
                DeleteArchived(note.Id);
            });
            if (confirmDelete.Content is TextBlock confirmLabel)
                confirmLabel.Foreground = Ui.TextBrush(Ui.ValidationInk);
            buttons.Children.Add(confirmDelete);
            cancel = Ui.Button("Cancelar", "Cancelar eliminar nota", () =>
            {
                confirmCard.Visibility = Visibility.Collapsed;
                Ui.FocusSoon(delete);
            });
            Grid.SetColumn(cancel, 1);
            buttons.Children.Add(cancel);
            confirm.Children.Add(buttons);
            var card = Ui.Card(confirm, 12);
            card.Visibility = Visibility.Collapsed;
            confirmCard = card;
            body.Children.Add(card);
        }
        else
        {
            var archive = Ui.Button("Archivar nota", "Archivar nota", () =>
            {
                FlushPendingEdit();
                string? id = editingId;
                if (id == null || Find(id) is not { } current || NoteEditing.IsEmpty(current))
                {
                    // Nothing written yet: there is nothing to archive.
                    GoBack();
                    return;
                }
                editing = false;
                editingId = null;
                slide = -1;
                Archive(id);
            });
            archive.IsEnabled = !string.IsNullOrWhiteSpace(text.Text);
            archiveButton = archive;
            body.Children.Add(archive);
        }

        body.Children.Add(
            Ui.Text(
                archived
                    ? "Restaura la nota para volver a editarla."
                    : "Se guarda automáticamente en este equipo. Esc vuelve a la lista.",
                11,
                Ui.MutedColor
            )
        );

        // Escape goes back to the list instead of closing the panel.
        body.AddHandler(
            UIElement.KeyDownEvent,
            new KeyEventHandler(
                (_, e) =>
                {
                    if (e.Key != VirtualKey.Escape)
                        return;
                    e.Handled = true;
                    ((App)Application.Current).RunUiAction(GoBack);
                }
            ),
            true
        );
        return (body, archived ? back : text, focus);
    }

    /// <summary>
    /// Saves the open note and returns to the list, focused on the row just edited. A note left
    /// empty is discarded: it has no content, so nothing is lost.
    /// </summary>
    void GoBack()
    {
        if (!editing)
            return;
        FlushPendingEdit();
        string? id = editingId;
        bool created = createdInEditor;
        bool archivedNote = Find(id)?.Archived == true;
        if (NoteEditing.DiscardEmpty(settings, null))
            Changed();
        editing = false;
        editingId = null;
        createdInEditor = false;
        if (Find(id) != null)
        {
            focusRowId = id;
            showArchivedNotes = archivedNote;
            if (created)
                enterRowId = id;
        }
        slide = -1;
        ShowNotes();
    }

    // Leaving the page (dismissal or another page): save the draft and drop empty notes.
    void ReleasePage()
    {
        // While closing, the final checkpoint has already written any draft and saves are over.
        if (work.Closing)
            return;
        bool changed = ApplyPendingEdit();
        changed |= NoteEditing.DiscardEmpty(settings, rebuilding && editing ? editingId : null);
        if (changed)
            Changed();
    }
}
