using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Brisa.WinUI;

/// <summary>
/// A choice card that behaves as one option of a radio group: UI Automation reports it as a
/// radio button with a selection state, only the selected card is a tab stop and the arrow keys,
/// Home and End move the selection (see <see cref="RadioCards"/>). It keeps the look of
/// <see cref="ChoiceUi.Card"/>: a 2 px outline, accent when selected.
/// </summary>
internal sealed class RadioCard : Button
{
    readonly UIElement? check;
    readonly Func<bool, string> describe;
    bool selected;

    /// <param name="content">The card's visible content.</param>
    /// <param name="check">A mark shown only while selected, so color is not the only cue.</param>
    /// <param name="describe">The accessible name for the selected or unselected state.</param>
    public RadioCard(UIElement content, UIElement? check, Func<bool, string> describe)
    {
        this.check = check;
        this.describe = describe;
        Content = content;
        MinWidth = 0;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Top;
        CornerRadius = new CornerRadius(12);
        Padding = new Thickness(10, 9, 10, 10);
        BorderThickness = new Thickness(2);
        Background = Ui.Brush(Ui.Surface);
        Paint();
    }

    public bool IsSelected
    {
        get => selected;
        set
        {
            if (selected == value)
                return;
            selected = value;
            Paint();
            if (FrameworkElementAutomationPeer.FromElement(this) is RadioCardPeer peer)
                peer.Notify(!value, value);
        }
    }

    /// <summary>Called when UI Automation selects this card.</summary>
    public Action? Selecting { get; set; }

    void Paint()
    {
        BorderBrush = selected
            ? Ui.SelectedOutline(Ui.Palette.EditingAccent)
            : Ui.Outline(Ui.Palette.ChoiceOutline);
        IsTabStop = selected;
        if (check != null)
            check.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(this, describe(selected));
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new RadioCardPeer(this);

    sealed class RadioCardPeer(RadioCard owner)
        : ButtonAutomationPeer(owner),
            ISelectionItemProvider
    {
        protected override AutomationControlType GetAutomationControlTypeCore() =>
            AutomationControlType.RadioButton;

        protected override string GetClassNameCore() => "RadioCard";

        protected override object GetPatternCore(PatternInterface patternInterface) =>
            patternInterface switch
            {
                PatternInterface.SelectionItem => this,
                PatternInterface.Invoke => null!,
                _ => base.GetPatternCore(patternInterface),
            };

        public void Notify(bool oldValue, bool newValue) =>
            RaisePropertyChangedEvent(
                SelectionItemPatternIdentifiers.IsSelectedProperty,
                oldValue,
                newValue
            );

        public bool IsSelected => owner.IsSelected;
        public IRawElementProviderSimple SelectionContainer => null!;

        public void Select() => owner.Selecting?.Invoke();

        public void AddToSelection() => owner.Selecting?.Invoke();

        public void RemoveFromSelection() { }
    }
}

/// <summary>A set of <see cref="RadioCard"/>s laid out in columns with radio-group keyboard behavior.</summary>
internal sealed class RadioCards
{
    readonly List<RadioCard> cards = [];
    readonly Action<int> choose;

    public Grid View { get; }

    public RadioCards(int columns, Action<int> choose)
    {
        this.choose = choose;
        View = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
        for (int c = 0; c < columns; c++)
            View.ColumnDefinitions.Add(new());
        View.KeyDown += OnKeyDown;
    }

    public IReadOnlyList<RadioCard> Cards => cards;

    public RadioCard? Selected => cards.FirstOrDefault(c => c.IsSelected);

    /// <summary>Replaces the cards; <paramref name="selected"/> is the selected index or -1.</summary>
    public void Set(
        IReadOnlyList<(UIElement Content, UIElement? Check, Func<bool, string> Describe)> contents,
        int selected
    )
    {
        cards.Clear();
        View.Children.Clear();
        View.RowDefinitions.Clear();
        int columns = Math.Max(1, View.ColumnDefinitions.Count);
        for (int i = 0; i < contents.Count; i++)
        {
            int index = i;
            var (content, check, describe) = contents[i];
            var card = new RadioCard(content, check, describe) { IsSelected = i == selected };
            card.Click += (_, _) => ((App)Application.Current).RunUiAction(() => choose(index));
            card.Selecting = () => choose(index);
            AutomationProperties.SetPositionInSet(card, i + 1);
            AutomationProperties.SetSizeOfSet(card, contents.Count);
            if (i % columns == 0)
                View.RowDefinitions.Add(new() { Height = GridLength.Auto });
            Grid.SetColumn(card, i % columns);
            Grid.SetRow(card, i / columns);
            View.Children.Add(card);
            cards.Add(card);
        }
        // Without a selection the first card takes the tab stop, so the group stays reachable.
        if (selected < 0 && cards.Count > 0)
            cards[0].IsTabStop = true;
    }

    public void Select(int index)
    {
        for (int i = 0; i < cards.Count; i++)
            cards[i].IsSelected = i == index;
    }

    void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        ChoiceMove? move = e.Key switch
        {
            VirtualKey.Left or VirtualKey.Up => ChoiceMove.Previous,
            VirtualKey.Right or VirtualKey.Down => ChoiceMove.Next,
            VirtualKey.Home => ChoiceMove.First,
            VirtualKey.End => ChoiceMove.Last,
            _ => null,
        };
        if (move is not { } direction || cards.Count == 0)
            return;
        int current = cards.FindIndex(c => c.FocusState != FocusState.Unfocused);
        if (current < 0)
            current = Math.Max(0, cards.FindIndex(c => c.IsSelected));
        int next = ChoiceNavigation.Move(current, cards.Count, direction);
        e.Handled = true;
        if (next == current && cards[next].IsSelected)
            return;
        ((App)Application.Current).RunUiAction(() => choose(next));
        if (next < cards.Count)
            cards[next].Focus(FocusState.Keyboard);
    }
}
