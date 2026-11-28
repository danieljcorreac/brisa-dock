using System.IO;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace Brisa.WinUI;

internal sealed partial class AppLibraryFeature
{
    int folderRequest;
    bool pickingShortcut;

    public async Task AddFolderShortcutAsync()
    {
        if (pickingShortcut)
            return;
        pickingShortcut = true;
        try
        {
            var picker = new FolderPicker();
            picker.FileTypeFilter.Add("*");
            var folder = await windowServices.PickForPanel(picker, () =>
                picker.PickSingleFolderAsync()
            );
            if (folder == null || work.Closing)
                return;
            if (settings.Apps.Count >= 20)
            {
                panels.ShowMessage(
                    "Dock completo",
                    "Puedes fijar hasta 20 accesos. Retira uno antes de añadir otra carpeta."
                );
                return;
            }
            if (PinApplication(folder.DisplayName, folder.Path, true))
                ShowAppsManager();
            else
                panels.ShowMessage(
                    "Carpeta ya fijada",
                    "Esta carpeta ya está en tus accesos. Puedes verla y organizarla en Aplicaciones y carpetas."
                );
        }
        catch (Exception e)
            when (e
                    is System.Runtime.InteropServices.COMException
                        or IOException
                        or UnauthorizedAccessException
            )
        {
            if (!work.Closing)
                panels.ShowMessage(
                    "No se pudo elegir la carpeta",
                    "Vuelve a intentarlo desde Aplicaciones y grupos."
                );
        }
        finally
        {
            pickingShortcut = false;
        }
    }

    public void ShowFolderStack(string path) =>
        _ = ((App)Application.Current).RunUiActionAsync(() => ShowFolderStackAsync(path));

    async Task ShowFolderStackAsync(string path)
    {
        string page = PageIds.FolderStackPrefix + ++folderRequest;
        string title = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        if (string.IsNullOrWhiteSpace(title))
            title = "Carpeta";
        panels.ShowPage(page, title, "VISTA RÁPIDA DE CARPETA", Ui.Text("Leyendo la carpeta…", 13));
        bool Current() => !work.Closing && panels.IsPageVisible(page);
        try
        {
            var listing = await Task.Run(() => FolderBrowser.Read(path), work.Lifetime)
                .WaitAsync(TimeSpan.FromSeconds(5), work.Lifetime);
            if (!Current())
                return;
            var body = Ui.Stack(12);
            body.Children.Add(Ui.Text(listing.Path, 11, Ui.MutedColor));
            body.Children.Add(
                Ui.Button("Abrir en el Explorador", "Abrir esta carpeta en el Explorador", () =>
                    windowServices.Launch(listing.Path)
                )
            );
            string? parent = Directory.GetParent(listing.Path)?.FullName;
            if (parent != null)
                body.Children.Add(
                    Ui.Button("Subir una carpeta", "Ver la carpeta superior", () =>
                        ShowFolderStack(parent)
                    )
                );
            var query = new TextBox
            {
                PlaceholderText = "Filtrar esta vista…",
                CornerRadius = new CornerRadius(12),
            };
            AutomationProperties.SetName(query, "Filtrar elementos de la carpeta");
            body.Children.Add(query);
            var results = Ui.Stack(10);
            body.Children.Add(results);
            bool first = true;
            void Render()
            {
                results.Children.Clear();
                var matches = listing
                    .Entries.Where(entry =>
                        entry.Name.Contains(query.Text, StringComparison.CurrentCultureIgnoreCase)
                    )
                    .ToArray();
                results.Children.Add(
                    Ui.Text(
                        $"{matches.Length} "
                            + (matches.Length == 1 ? "elemento" : "elementos")
                            + (listing.Truncated ? " · vista parcial" : ""),
                        11,
                        Ui.MutedColor
                    )
                );
                if (matches.Length == 0)
                    results.Children.Add(
                        Ui.Text(
                            listing.Entries.Count == 0
                                ? "Esta carpeta está vacía."
                                : "No hay coincidencias en esta vista.",
                            13,
                            Ui.MutedColor
                        )
                    );
                var cards = matches.Select(entry =>
                {
                    var content = Ui.Stack(7);
                    content.Children.Add(
                        Ui.Glyph(
                            entry.Directory ? "\uE8B7" : "\uE8A5",
                            26,
                            entry.Directory ? Ui.Palette.FolderGlyph : Ui.MutedColor
                        )
                    );
                    var name = Ui.Text(entry.Name, 12, bold: true);
                    name.MaxLines = 2;
                    name.TextTrimming = TextTrimming.CharacterEllipsis;
                    content.Children.Add(name);
                    var button = Ui.Button(content, "Abrir " + entry.Name, () =>
                    {
                        if (entry.Directory)
                            ShowFolderStack(entry.Path);
                        else
                            windowServices.Launch(entry.Path);
                    });
                    button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                    return (FrameworkElement)button;
                });
                var grid = ChoiceUi.Group(2, cards);
                results.Children.Add(grid);
                // The first listing slides in once; filtering swaps results in place.
                if (first)
                    Ui.Enter(grid);
                first = false;
            }
            // Filter after a short pause in typing instead of rebuilding every card per key.
            var debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) };
            debounce.Tick += (_, _) =>
            {
                debounce.Stop();
                if (Current())
                    Render();
            };
            query.TextChanged += (_, _) =>
            {
                debounce.Stop();
                debounce.Start();
            };
            Render();
            if (listing.Truncated)
                body.Children.Add(
                    Ui.Text(
                        "La vista rápida muestra hasta 200 elementos. Abre el Explorador para consultar la carpeta completa.",
                        11,
                        Ui.MutedColor
                    )
                );
            // Filtering shortens or lengthens the list; the panel height follows it.
            var live = new LiveDockPage(page, title, "VISTA RÁPIDA DE CARPETA", body, () => { });
            panels.ShowLivePage(live);
            LivePageLayout.FollowHeight(panels, live, body);
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
            when (e
                    is IOException
                        or UnauthorizedAccessException
                        or TimeoutException
                        or ArgumentException
            )
        {
            if (Current())
                panels.ShowMessage(
                    "Carpeta no disponible",
                    "La carpeta ha cambiado, no tienes acceso o la lectura está tardando demasiado. Puedes volver a intentarlo desde su acceso."
                );
        }
    }
}
