using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Brisa.WinUI;

using static Brisa.WinUI.MetricTiles;

internal sealed class NotesFeature(
    IDockSettings preferences,
    IDockPanels panels,
    IDockWork work,
    IDockTiles tiles,
    TimeProvider time
) : IDockWidget
{
    DockSettings settings => preferences.Settings;
    string? selectedNoteId;
    bool showArchivedNotes;
    Action? tileUpdate;
    public string Id => WidgetIds.Notes;

    public void OpenPanel() => ShowNotes();

    public void Tick(DateTimeOffset now) => tileUpdate?.Invoke();

    public void Dispose() => tileUpdate = null;

    public void Deactivate() => Dispose();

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
        void UpdateNotes()
        {
            var notes = settings
                .Notes.Where(n => !n.Archived)
                .OrderByDescending(n => n.UpdatedAt)
                .ToArray();
            value.Text = notes.FirstOrDefault() is NoteItem latest
                ? CoreText.NoteTitle(latest.Text)
                : "Nueva nota";
            caption.Text = notes.Length == 1 ? "1 NOTA" : $"{notes.Length} NOTAS";
        }
        var content = Ui.Stack(9, true);
        content.Children.Add(Ui.Glyph("\uE70B", 22, Ui.Accent));
        content.Children.Add(line);
        tileUpdate = UpdateNotes;
        return tiles.Tile(content, "Mis notas", openPanel, 158);
    }

    public void ShowNotes()
    {
        var body = Ui.Stack(10);
        var top = Ui.Stack(8, true);
        var create = Ui.Button("+ Nueva", "Crear nueva nota", () =>
        {
            if (settings.Notes.Count >= 100)
            {
                panels.ShowMessage(
                    "Notas",
                    "Hay un l\u00edmite de 100 notas, incluidas las archivadas."
                );
                return;
            }
            var note = new NoteItem(Guid.NewGuid().ToString("N"), "", time.GetLocalNow());
            settings.Notes.Add(note);
            selectedNoteId = note.Id;
            showArchivedNotes = false;
            preferences.Save();
            ShowNotes();
        });
        top.Children.Add(create);
        top.Children.Add(
            Ui.Button(
                showArchivedNotes ? "Ver activas" : "Archivadas",
                "Alternar notas archivadas",
                () =>
                {
                    showArchivedNotes = !showArchivedNotes;
                    selectedNoteId = null;
                    ShowNotes();
                }
            )
        );
        body.Children.Add(top);
        var visible = settings
            .Notes.Where(n => n.Archived == showArchivedNotes)
            .OrderByDescending(n => n.UpdatedAt)
            .ToArray();
        var selected = visible.FirstOrDefault(n => n.Id == selectedNoteId)
            ?? visible.FirstOrDefault();
        selectedNoteId = selected?.Id;
        if (visible.Length > 0)
        {
            var picker = new ComboBox
            {
                Header = showArchivedNotes ? "Notas archivadas" : "Tus notas",
                ItemsSource = visible.Select(n => CoreText.NoteTitle(n.Text)).ToArray(),
                SelectedIndex = Array.IndexOf(visible, selected),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MaxDropDownHeight = 240,
            };
            picker.SelectionChanged += (_, _) =>
            {
                if (picker.SelectedIndex >= 0)
                {
                    selectedNoteId = visible[picker.SelectedIndex].Id;
                    ShowNotes();
                }
            };
            body.Children.Add(picker);
        }
        if (selected != null)
        {
            var text = new TextBox
            {
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                MinHeight = 220,
                MaxHeight = 340,
                MaxLength = 10000,
                PlaceholderText = "Una idea para despu\u00e9s\u2026",
                CornerRadius = new CornerRadius(12),
                IsReadOnly = selected.Archived,
                Text = NoteText.Normalize(selected.Text),
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(text, "Contenido de la nota");
            text.TextChanged += (_, _) =>
            {
                int i = settings.Notes.FindIndex(n => n.Id == selected.Id);
                if (i < 0)
                    return;
                settings.Notes[i] = settings.Notes[i] with
                {
                    Text = NoteText.Normalize(text.Text),
                    UpdatedAt = time.GetLocalNow(),
                };
                settings.Note = NoteText.Normalize(text.Text);
                preferences.Save();
                tileUpdate?.Invoke();
            };
            body.Children.Add(text);
            body.Children.Add(
                Ui.Button(
                    selected.Archived ? "Restaurar nota" : "Archivar nota",
                    selected.Archived ? "Restaurar nota" : "Archivar nota",
                    () =>
                    {
                        int i = settings.Notes.FindIndex(n => n.Id == selected.Id);
                        if (i >= 0)
                            settings.Notes[i] = settings.Notes[i] with
                            {
                                Archived = !selected.Archived,
                            };
                        selectedNoteId = null;
                        preferences.Save();
                        ShowNotes();
                        work.RefreshWidget(WidgetIds.Notes);
                    }
                )
            );
            body.Children.Add(
                Ui.Text(
                    "Guardado autom\u00e1tico local. Las notas archivadas se pueden restaurar.",
                    11,
                    Ui.MutedColor
                )
            );
        }
        else
            body.Children.Add(
                Ui.Text(
                    showArchivedNotes
                        ? "No tienes notas archivadas."
                        : "Crea una nota para guardar una idea.",
                    14,
                    Ui.MutedColor
                )
            );
        panels.ShowPage(PageIds.Notes, "Para despu\u00e9s", "TU COLECCI\u00d3N DE NOTAS", body);
    }
}
