using System.Globalization;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Media.Control;

namespace Brisa.WinUI;

public sealed partial class MainWindow
{
    string galleryCategory = "Todos";

    void ShowGallery()
    {
        var body = Ui.Stack(16);
        body.Children.Add(
            Ui.Text(
                $"{settings.Widgets.Count} widgets en tu dock · Vistas de ejemplo",
                12,
                Ui.MutedColor
            )
        );
        var organization = Ui.Stack(10);
        organization.Children.Add(
            Ui.Button("Organizar los widgets de mi dock", "Organizar widgets existentes", ShowOrder)
        );
        if (
            !galleryPositionChosen
            || (galleryInsertAfter != null && !settings.Widgets.Contains(galleryInsertAfter))
        )
            galleryInsertAfter = settings.Widgets.LastOrDefault();
        var positions = new[] { "Al principio" }
            .Concat(settings.Widgets.Select(id => "Después de " + WidgetCatalog.Find(id)!.Name))
            .ToArray();
        var insertAt = new ComboBox
        {
            Header = "Colocar los nuevos widgets",
            ItemsSource = positions,
            SelectedIndex =
                galleryInsertAfter == null
                    ? 0
                    : Math.Max(0, settings.Widgets.IndexOf(galleryInsertAfter) + 1),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        insertAt.SelectionChanged += (_, _) =>
        {
            galleryPositionChosen = true;
            galleryInsertAfter =
                insertAt.SelectedIndex <= 0 ? null : settings.Widgets[insertAt.SelectedIndex - 1];
        };
        organization.Children.Add(insertAt);
        var search = new TextBox
        {
            PlaceholderText = "Buscar widgets…",
            Text = galleryQuery,
            CornerRadius = new CornerRadius(12),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(search, "Buscar widgets");
        body.Children.Add(search);
        var categoryNames = new[] { "Todos" }
            .Concat(WidgetCatalog.All.Select(w => w.Category).Distinct())
            .ToArray();
        var category = new ComboBox
        {
            ItemsSource = categoryNames,
            SelectedItem = galleryCategory,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(category, "Categoría de widgets");
        body.Children.Add(category);
        body.Children.Add(
            new Expander
            {
                Header = "Orden y posición al añadir",
                Content = organization,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            }
        );
        var categories = Ui.Stack(14);
        body.Children.Add(categories);
        void Render()
        {
            categories.Children.Clear();
            var matches = WidgetCatalog
                .All.Where(w =>
                    (galleryCategory == "Todos" || w.Category == galleryCategory)
                    && (
                        string.IsNullOrWhiteSpace(search.Text)
                        || (w.Name + " " + w.Description).Contains(
                            search.Text,
                            StringComparison.CurrentCultureIgnoreCase
                        )
                    )
                )
                .ToArray();
            foreach (var group in matches.GroupBy(w => w.Category))
            {
                categories.Children.Add(
                    Ui.Text(group.Key.ToUpperInvariant(), 11, Ui.MutedColor, true)
                );
                var grid = new Grid { ColumnSpacing = 12, RowSpacing = 12 };
                grid.ColumnDefinitions.Add(new());
                grid.ColumnDefinitions.Add(new());
                int i = 0;
                foreach (var d in group)
                {
                    if (i % 2 == 0)
                        grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
                    var content = Ui.Stack(10);
                    content.Children.Add(WidgetSample(d));
                    content.Children.Add(Ui.Text(d.Name, 15, bold: true));
                    content.Children.Add(Ui.Text(d.Description, 12, Ui.MutedColor));
                    bool active = settings.Widgets.Contains(d.Id);
                    content.Children.Add(
                        Ui.Text(
                            active ? "✓ En tu dock" : "Disponible",
                            11,
                            active ? Ui.Accent : Ui.MutedColor,
                            active
                        )
                    );
                    content.Children.Add(
                        Ui.Button(
                            active ? "Quitar del dock" : "+ Añadir al dock",
                            (active ? "Quitar " : "Añadir ") + d.Name,
                            () =>
                            {
                                if (active)
                                {
                                    RemoveWidgetAnimated(d.Id);
                                    ShowGallery();
                                    return;
                                }
                                WidgetOrder.InsertAfter(settings.Widgets, d.Id, galleryInsertAfter);
                                galleryInsertAfter = d.Id;
                                galleryPositionChosen = true;
                                Save();
                                BuildDock();
                                ShowGallery();
                            },
                            !active
                        )
                    );
                    var card = Ui.Card(content);
                    Grid.SetRow(card, i / 2);
                    Grid.SetColumn(card, i % 2);
                    grid.Children.Add(card);
                    i++;
                }
                categories.Children.Add(grid);
            }
            if (matches.Length == 0)
                categories.Children.Add(
                    Ui.Text("No hay widgets con ese nombre.", 13, Ui.MutedColor)
                );
        }
        category.SelectionChanged += (_, _) =>
        {
            galleryCategory = category.SelectedItem as string ?? "Todos";
            Render();
        };
        search.TextChanged += (_, _) =>
        {
            galleryQuery = search.Text;
            Render();
        };
        Render();
        ShowPage(PageIds.Gallery, "Explora tus widgets", "COLECCIÓN", body, true);
    }

    void ShowSettings() => ShowPreferencesHome();
}
