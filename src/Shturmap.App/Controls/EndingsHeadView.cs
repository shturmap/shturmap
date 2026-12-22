using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.Session;
using static Shturmap.App.Controls.EndingsPieces;

namespace Shturmap.App.Controls;

/// <summary>
/// What stands over the endings graph (docs/QUESTVIEW.md §21, <i>Above the graph</i>): the endings as cards, what comes next
/// or must be decided now, and the trader's quest that closes an ending. A card stays the same button whatever it says.
/// </summary>
internal sealed partial class EndingsHeadView : Grid
{
    /// <summary>Everything ends: <see cref="Pressed"/>'s key of the button All.</summary>
    public const string All = "all";

    // Under this much room the cards stand two by two and the boxes under each other.
    private const double Beside = 450;

    private const double Widest = 1520, Across = 14;

    private readonly TextBlock _line = Text("", 11, "MutedBrush");
    private readonly EndingsButton _all;
    private readonly Border _allFrame = new() { BorderThickness = new Thickness(1) };
    private readonly Rectangle _allBar = Bar(3);
    private readonly TextBlock _allWord = Text("", 12.5);
    private readonly Grid _cards = new();
    private readonly Grid _notes = new();
    private readonly StackPanel _page = new();
    private readonly Dictionary<string, Card> _byEnding = new(StringComparer.Ordinal);
    private readonly Dictionary<string, EndingsButton> _buttons = new(StringComparer.Ordinal);
    private string? _notesOf;
    private EndingsButton? _rival;
    private double _room;

    public EndingsHeadView()
    {
        BorderBrush = Res("LineBrush");
        BorderThickness = new Thickness(0, 0, 0, 1);
        Padding = new Thickness(EndingsLayout.Left, 10, EndingsLayout.Right, 10);
        _line.Style = (Style)Application.Current.Resources["EyebrowText"];
        _line.Margin = default;
        _line.VerticalAlignment = VerticalAlignment.Center;
        var face = new Grid();
        face.Children.Add(_allBar);
        _allWord.Margin = new Thickness(12, 3, 12, 3);
        face.Children.Add(_allWord);
        _allFrame.Child = face;
        _all = Button(All, _allFrame, "");
        _all.VerticalAlignment = VerticalAlignment.Center;
        var top = new Grid { ColumnSpacing = 12, Margin = new Thickness(0, 0, 0, 6) };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.Children.Add(_line);
        SetColumn(_all, 1);
        top.Children.Add(_all);
        _page.HorizontalAlignment = HorizontalAlignment.Left;
        _page.Children.Add(top);
        _page.Children.Add(_cards);
        _page.Children.Add(_notes);
        Children.Add(_page);
    }

    /// <summary>A card ("card:savior"), <see cref="All"/>, or what a box shows ("part:…", "fork:…") clicked.</summary>
    public event Action<string>? Pressed;

    /// <summary>A shown button by its key, or null.</summary>
    public EndingsButton? ButtonOf(string key) => key == All ? _all : key.StartsWith("card:", StringComparison.Ordinal) ? _byEnding.GetValueOrDefault(key[5..])?.Button : _buttons.GetValueOrDefault(key);

    /// <summary>Its words for the width it stands in.</summary>
    public void Show(EndingsHead head, double width, bool motion)
    {
        var room = Math.Max(1, Math.Min(width - EndingsLayout.Left - EndingsLayout.Right, Widest * TextScale.Effective));
        _page.Width = room;
        // The button keeps its room beside the words, which wrap.
        _line.MaxWidth = Math.Max(100, room - 110 * TextScale.Effective);
        _line.Text = Caps.Of(head.Line);
        var all = head.Cards.All(c => !c.Chosen);
        _allWord.Text = ViewTexts.EndingsAllWays;
        _allWord.Foreground = Res(all ? "AmberBrush" : "InkBrush");
        _allFrame.Background = Res(all ? "RaisedBrush" : "CardBrush");
        _allFrame.BorderBrush = Res("LineStrongBrush");
        _allBar.Visibility = all ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(_all, ViewTexts.EndingsAllWays);
        _all.Toggled = all;
        AutomationProperties.SetName(_cards, head.Line);

        if (!_byEnding.Keys.SequenceEqual(head.Cards.Select(c => c.Ending)))
        {
            _byEnding.Clear();
            _cards.Children.Clear();
            foreach (var card in head.Cards)
            {
                var made = new Card(this, card.Ending);
                _byEnding[card.Ending] = made;
                _cards.Children.Add(made.Button);
            }
        }
        foreach (var card in head.Cards)
            _byEnding[card.Ending].Say(card, motion);

        // The boxes are made anew when they say something else; the focus stays on the one that shows the same.
        var said = string.Join('\n', head.Notes.Select(n => $"{n.Key}|{n.Alert}|{n.Said}").Append(head.Rival?.Say).Append(Core.UiLanguage.Code)) + TextScale.Effective;
        if (said != _notesOf)
        {
            _notesOf = said;
            var focused = _buttons.FirstOrDefault(b => b.Value.FocusState != FocusState.Unfocused);
            var how = focused.Value?.FocusState ?? FocusState.Unfocused;
            _notes.Children.Clear();
            _buttons.Clear();
            if (_rival is not null)
                _page.Children.Remove(_rival);
            _rival = null;
            foreach (var note in head.Notes)
                _notes.Children.Add(Box(note));
            if (head.Rival is { } rival)
            {
                var words = Text("", 12, "MutedBrush");
                words.Inlines.Add(Run(rival.Ask, "InkBrush", strong: true));
                words.Inlines.Add(Run(" " + rival.Say));
                words.VerticalAlignment = VerticalAlignment.Center;
                var mark = ForkMark(decides: true, 20);
                mark.VerticalAlignment = VerticalAlignment.Center;
                _rival = Button(rival.Key, Line(mark, words, null, 8, new Thickness(2, 2, 6, 2)), rival.Ask + " " + rival.Say);
                _rival.HorizontalAlignment = HorizontalAlignment.Left;
                _rival.Margin = new Thickness(0, 8, 0, 0);
                _buttons[rival.Key] = _rival;
                _page.Children.Add(_rival);
            }
            if (focused.Key is { } key && how != FocusState.Unfocused)
                (_buttons.GetValueOrDefault(key) ?? _all).Focus(how);
            _room = 0;
        }
        if (Math.Abs(room - _room) < 0.5)
            return;
        _room = room;
        Arrange(_cards, room >= Beside ? _cards.Children.Count : 2, room >= Beside ? Across : 6);
        Arrange(_notes, room >= Beside ? _notes.Children.Count : 1, Across);
        _notes.Margin = new Thickness(0, 10, 0, 0);
    }

    // As many side by side as told, one width each.
    private static void Arrange(Grid grid, int across, double gap)
    {
        (grid.ColumnSpacing, grid.RowSpacing) = (gap, Math.Min(gap, 10));
        grid.ColumnDefinitions.Clear();
        grid.RowDefinitions.Clear();
        for (var i = 0; i < across; i++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var i = 0; i < grid.Children.Count; i++)
        {
            if (i % Math.Max(1, across) == 0)
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            SetColumn((FrameworkElement)grid.Children[i], i % across);
            SetRow((FrameworkElement)grid.Children[i], i / across);
        }
    }

    private static Rectangle Bar(double width) => new() { Width = width, Fill = Res("AmberBrush"), HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false };

    private EndingsButton Button(string key, UIElement content, string name)
    {
        var button = new EndingsButton(key, content, name);
        button.Click += (_, _) => Pressed?.Invoke(key);
        return button;
    }

    private FrameworkElement Box(EndingsNote note)
    {
        var head = Text(Caps.Of(note.Head), 11, note.Alert ? "AmberBrush" : "MutedBrush");
        head.Style = (Style)Application.Current.Resources["EyebrowText"];
        head.Margin = default;
        FrameworkElement top = head;
        if (note.Alert)
        {
            var warn = Drawing("M10 3L18 16.5H2ZM10 8V12.2M10 13.6V15", 20, 16, null, "AmberBrush", 1.5);
            top = Line(warn, head, null, 6, default);
        }
        FrameworkElement body;
        if (note.Title is null)
        {
            body = Text(note.Line, 13);
            body.Margin = new Thickness(0, 3, 0, 0);
        }
        else
        {
            var title = Text(note.Title, 13.5, strong: true);
            if (note.Wanted is { } wanted)
                title.Inlines.Add(Run(" " + wanted, "AmberBrush"));
            FrameworkElement mark = note.Decides is { } decides ? ForkMark(decides, 24) : new KindGlyph { Kind = note.Kind ?? default, Brush = Res("AmberBrush"), Margin = new Thickness(0, 2, 0, 0) };
            Quiet(mark);
            body = Line(mark, Stack(title, Text(note.Line, 11.5, note.Alert ? "InkBrush" : "MutedBrush")), null, 9, new Thickness(0, 3, 0, 0));
        }
        var words = Stack(top, body);
        words.Padding = new Thickness(note.Alert ? 14 : 10, 6, 10, 7);
        var face = new Grid();
        face.Children.Add(words);
        if (note.Alert)
            face.Children.Add(Bar(4));
        var frame = new Border { Background = Res(note.Alert ? "RaisedBrush" : "RailBrush"), BorderBrush = Res(note.Alert ? "LineStrongBrush" : "LineBrush"), BorderThickness = new Thickness(1) };
        if (note.Key is not { } key)
        {
            frame.Child = face;
            return frame;
        }
        var button = Button(key, face, note.Said);
        button.VerticalAlignment = VerticalAlignment.Stretch;
        button.VerticalContentAlignment = VerticalAlignment.Stretch;
        _buttons[key] = button;
        frame.Child = button;
        return frame;
    }

    // An ending's card: its name and state, what it is, the reward in short.
    private sealed class Card
    {
        private readonly Border _frame = new() { BorderThickness = new Thickness(1) };
        private readonly SolidColorBrush _line = Own("LineBrush");
        private readonly Rectangle _bar = Bar(3);
        private readonly TextBlock _name = Text("", 16, strong: true, condensed: true), _state = Text("", 11), _short = Text("", 13), _reward = Text("", 11.5, "MutedBrush");

        public Card(EndingsHeadView head, string ending)
        {
            _state.Margin = new Thickness(0, 4, 0, 0);
            var words = Stack(Line(null, _name, _state, 6, default), _short, _reward);
            words.Padding = new Thickness(10, 6, 10, 7);
            var face = new Grid();
            face.Children.Add(words);
            face.Children.Add(_bar);
            _frame.BorderBrush = _line;
            _frame.Child = face;
            Button = head.Button("card:" + ending, _frame, "");
            Button.VerticalContentAlignment = VerticalAlignment.Stretch;
        }

        public EndingsButton Button { get; }

        public void Say(EndingsCard card, bool motion)
        {
            var closed = card.Known == EndingState.Closed;
            (_name.Text, _state.Text, _short.Text, _reward.Text) = (card.Name, card.State, card.Short, card.Reward);
            _name.Foreground = Res(closed ? "MutedBrush" : card.Chosen ? "AmberBrush" : "InkBrush");
            _state.Foreground = Res(closed ? "MutedBrush" : card.Known is EndingState.Yours or EndingState.Reached ? "AmberBrush" : "InkBrush");
            _short.Foreground = Res(closed ? "MutedBrush" : "InkBrush");
            _frame.Background = closed ? null : Res(card.Chosen ? "RaisedBrush" : "CardBrush");
            Fade(_line, Colour(!card.Chosen ? "LineBrush" : closed ? "LineStrongBrush" : "AmberBrush"), motion);
            _bar.Fill = Res(closed ? "MutedBrush" : "AmberBrush");
            _bar.Visibility = card.Chosen ? Visibility.Visible : Visibility.Collapsed;
            ToolTipService.SetToolTip(Button, card.Tip);
            AutomationProperties.SetName(Button, card.Said);
            Button.Toggled = card.Chosen;
        }
    }
}
