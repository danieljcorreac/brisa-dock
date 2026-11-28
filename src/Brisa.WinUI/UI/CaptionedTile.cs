using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

internal sealed class CaptionedTile
{
    public CaptionedTile(WidgetDefinition definition, bool spacedCaption)
    {
        Body = Ui.Stack(2);
        Body.Width = definition.Width - 12;
        Body.HorizontalAlignment = HorizontalAlignment.Center;
        Face = new Grid { Height = 34, HorizontalAlignment = HorizontalAlignment.Stretch };
        Value = Ui.Text("", 18, bold: true);
        Value.TextAlignment = TextAlignment.Center;
        Value.TextWrapping = TextWrapping.NoWrap;
        Value.HorizontalAlignment = HorizontalAlignment.Center;
        Caption = Ui.Text(definition.Name.ToUpperInvariant(), 10, Ui.MutedColor);
        if (spacedCaption)
            Caption.CharacterSpacing = 100;
        Caption.Height = 14;
        Caption.TextWrapping = TextWrapping.NoWrap;
        Caption.TextAlignment = TextAlignment.Center;
        Caption.HorizontalAlignment = HorizontalAlignment.Center;
        Caption.MaxWidth = definition.Width - 12;
        Caption.TextTrimming = TextTrimming.CharacterEllipsis;
        Body.Children.Add(Face);
        Body.Children.Add(Caption);
    }

    public StackPanel Body { get; }
    public Grid Face { get; }
    public TextBlock Value { get; }
    public TextBlock Caption { get; }

    /// <summary>
    /// Adds a 34 px <see cref="MeterRing"/> with the value text centred inside. Write whole
    /// numbers without the percent sign so "100" fits; the caption names the reading.
    /// </summary>
    public MeterRing AddRing(string ink)
    {
        var face = new Grid
        {
            Width = 34,
            Height = 34,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        var ring = new MeterRing(34, 3, ink);
        face.Children.Add(ring);
        Value.FontSize = 11;
        face.Children.Add(Value);
        Face.Children.Add(face);
        return ring;
    }

    public QuotaMeter AddProgress(double width, string ink)
    {
        var progress = new QuotaMeter(0, 3, ink)
        {
            Width = width,
            VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        Face.Children.Add(progress);
        return progress;
    }
}
