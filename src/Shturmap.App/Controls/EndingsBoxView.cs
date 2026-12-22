using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Shturmap.Session;
using static Shturmap.App.Controls.EndingsPieces;

namespace Shturmap.App.Controls;

/// <summary>
/// A box of the endings graph (docs/QUESTVIEW.md §21, <i>The graph</i>): a part, a stretch of parts, a decision, an answer, an
/// ending, or what is done. Its words are made anew only when they change; how it stands to the chosen way is painted over them.
/// </summary>
internal sealed partial class EndingsBoxView : Grid, ILiftable
{
    private readonly Border _frame = new() { BorderThickness = new Thickness(1) };
    private readonly SolidColorBrush _line = Own("LineBrush");
    private readonly Microsoft.UI.Xaml.Shapes.Rectangle _here = new() { Width = 4, Fill = Res("AmberBrush"), HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
    private readonly Border _outline = new() { BorderBrush = Res("AmberBrush"), IsHitTestVisible = false };
    private readonly List<EndingsButton> _buttons = [];
    private readonly List<(EndingsAnswer Answer, TextBlock Word, TextBlock? For, FrameworkElement Bar)> _answers = [];
    private string? _made;
    private string _plain = "LineBrush";
    private bool _over;

    public EndingsBoxView()
    {
        _frame.BorderBrush = _line;
        Children.Add(_frame);
        Children.Add(_here);
        Children.Add(_outline);
        GotFocus += (_, _) => Dim(motion: false);
        LostFocus += (_, _) => Dim(motion: false);
    }

    public EndingsBox? Box { get; private set; }

    public Panel LiftHost => this;

    public Windows.UI.Color LiftGround => (_frame.Background as SolidColorBrush)?.Color ?? Colour("CardBrush");

    /// <summary>A click, Enter or Space on something in it, by its key: "part:…", "fork:…", "end:…", "stretch:…", "done:…",
    /// "past".</summary>
    public event Action<string>? Pressed;

    public IReadOnlyList<EndingsButton> Buttons => _buttons;

    /// <summary>Its words, for a width: answers inside a decision stand side by side from 360 DIP on.</summary>
    public void Fill(EndingsBox box, double width)
    {
        var made = Signature(box, width);
        Box = box;
        if (made == _made)
        {
            for (var i = 0; i < _answers.Count; i++)
                _answers[i] = _answers[i] with { Answer = Answers(box)[i] };
            return;
        }
        _made = made;
        _buttons.Clear();
        _answers.Clear();
        _plain = "LineBrush";
        _frame.Background = Res("CardBrush");
        _frame.Child = box switch
        {
            EndingsPastBox past => Past(past),
            EndingsUnfoldedBox => Unfolded(),
            EndingsPartBox part => Row(part.Row),
            EndingsStretchBox stretch => Stretch(stretch),
            EndingsForkBox fork => Fork(fork, width),
            EndingsAnswerBox answer => AnswerBox(answer),
            EndingsMadeBox { Made: var decision } => Made(decision, 24, new Thickness(10, 6, 10, 6), Glyph("\uE73E", 12, "MutedBrush", new Thickness(0, 4, 0, 0))),
            EndingsEndBox end => End(end),
            _ => null,
        };
        _here.Visibility = box.Now ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>How it stands to the chosen way, and what of it the details show.</summary>
    /// <param name="way">The colour of the chosen way: Amber, or Muted for a closed ending's.</param>
    public void Paint(string? shown, string way, bool motion)
    {
        if (Box is not { } box)
            return;
        // What is done and an answer keep their frame on the way: the line and the answer's bar say it.
        Fade(_line, Colour(box.Light == EndingsLight.Way && box is not (EndingsPastBox or EndingsAnswerBox) ? way : _plain), motion);
        foreach (var button in _buttons)
            button.Shown(button.Action == shown && button.Action.StartsWith("part:", StringComparison.Ordinal), raised: true);
        _outline.BorderThickness = new Thickness(shown is not null && !shown.StartsWith("part:", StringComparison.Ordinal) && _buttons.Any(b => b.Action == shown) && box is not EndingsAnswerBox ? 1.5 : 0);
        foreach (var (answer, word, needed, bar) in _answers)
        {
            word.Foreground = Res(answer.Mine == false ? "MutedBrush" : answer.Wanted ? "AmberBrush" : "InkBrush");
            bar.Visibility = answer.Wanted ? Visibility.Visible : Visibility.Collapsed;
            // Its room is kept while it isn't said, so choosing an ending moves nothing.
            if (needed is not null)
            {
                needed.Text = answer.For;
                needed.Opacity = answer.Wanted ? 1 : 0;
            }
        }
        for (var i = 0; i < _answers.Count; i++)
            if (_buttons.FirstOrDefault(b => b.Action == "answer:" + _answers[i].Answer.Side) is { } button)
                AutomationProperties.SetName(button, _answers[i].Answer.Name);
        Dim(motion);
    }

    // Off the way it stands back, but never under the pointer or with the focus.
    private void Dim(bool motion)
    {
        if (Box is null)
            return;
        var focused = _buttons.Any(b => b.FocusState == FocusState.Keyboard);
        var to = Box.Light != EndingsLight.Dim || _over || focused ? 1 : DimBox;
        if (Math.Abs(_frame.Opacity - to) < 0.01)
            return;
        if (motion)
            QuestMotion.Run(_frame, null, null, to, 180, QuestMotion.Out);
        else
        {
            QuestMotion.Stop(_frame);
            _frame.Opacity = to;
        }
        _here.Opacity = to;
    }

    private EndingsButton Button(string action, UIElement content, string name, string? ground = null)
    {
        var button = new EndingsButton(action, content, name, ground);
        // An answer is a click on its decision.
        button.Click += (_, _) => Pressed?.Invoke(action.StartsWith("answer:", StringComparison.Ordinal) && _answers.Count > 0 ? "fork:" + _answers[0].Answer.Fork : action);
        button.Over += at =>
        {
            _over = at > 0;
            Dim(motion: false);
        };
        _buttons.Add(button);
        return button;
    }

    private static Border Ruled(UIElement child) => new() { BorderBrush = Res("LineBrush"), BorderThickness = new Thickness(0, 1, 0, 0), Child = child };

    private StackPanel Past(EndingsPastBox past)
    {
        _frame.Background = Res("RailBrush");
        var words = Stack(Text(SessionTexts.EndingsDoneSoFar, 13, strong: true), Text(past.Count, 11.5, "MutedBrush"));
        var link = Text(SessionTexts.EndingsShow, 12.5, "AmberBrush");
        link.VerticalAlignment = VerticalAlignment.Center;
        var stack = Stack(Button("past", Line(null, words, link, 10, new Thickness(10, 6, 10, 6)), EndingsGraph.Sentences(past.Name, SessionTexts.EndingsShow)));
        foreach (var made in past.Made)
            stack.Children.Add(Ruled(Made(made, 20, new Thickness(10, 4, 10, 4), null)));
        return stack;
    }

    private EndingsButton Unfolded()
    {
        _frame.Background = Res("RailBrush");
        var link = Text(SessionTexts.EndingsFold, 12.5, "AmberBrush");
        link.VerticalAlignment = VerticalAlignment.Center;
        return Button("past", Line(null, Text(SessionTexts.EndingsAllShown, 13, strong: true), link, 10, new Thickness(10, 6, 10, 6)), Box!.Name);
    }

    private EndingsButton Made(EndingsMade made, double size, Thickness padding, FrameworkElement? mark)
    {
        var words = Stack(Text(made.Question, 12.5, strong: true), Text(made.Said, 11.5, "MutedBrush"));
        var glyph = ForkMark(made.Decides, size, quiet: mark is null);
        glyph.VerticalAlignment = VerticalAlignment.Center;
        return Button("fork:" + made.Fork, Line(glyph, words, mark, 9, padding), EndingsGraph.Sentences(made.Question, made.Said));
    }

    private EndingsButton Row(EndingsRow row)
    {
        var quiet = row.Step.Done;
        var glyph = new KindGlyph { Kind = row.Step.Kind, Brush = Res(quiet ? "MutedBrush" : "AmberBrush"), Margin = new Thickness(0, 1, 0, 0) };
        Quiet(glyph);
        var words = Stack(Text(row.Step.Title, 12.5, quiet ? "MutedBrush" : "InkBrush", strong: true), Meta(row));
        var padding = new Thickness(row.Step.Head is not null ? 18 : row.Step.Now ? 12 : 10, 5, 8, 6);
        return Button(row.Key, Line(glyph, words, StateMark(row.Step.Now, row.Step.Done), 8, padding), row.Name, row.Step.Now ? "RaisedBrush" : null);
    }

    private StackPanel Stretch(EndingsStretchBox stretch)
    {
        var sub = Text("", 11.5, "MutedBrush");
        sub.Inlines.Add(Run(stretch.Count));
        if (stretch.Cost is { } cost)
        {
            sub.Inlines.Add(Run(" · "));
            sub.Inlines.Add(Run(cost, stretch.Done ? null : "InkBrush"));
        }
        var words = Stack(Text(stretch.Title, 13, stretch.Done ? "MutedBrush" : "InkBrush", strong: true), sub);
        var chevron = Glyph(stretch.Open ? "\uE70D" : "\uE76C", 10, "MutedBrush", new Thickness(3, 4, 3, 0));
        Quiet(chevron);
        var head = Button("stretch:" + stretch.Id, Line(chevron, words, null, 6, new Thickness(6, 6, 10, 7)), stretch.Name);
        head.Expandable = stretch.Open;
        var stack = Stack(head);
        if (!stretch.Open)
        {
            foreach (var row in stretch.Rows)
                stack.Children.Add(Ruled(Row(row)));
            return stack;
        }
        var rows = new StackPanel { Padding = new Thickness(0, 3, 0, 3) };
        if (stretch.Hidden > 0)
        {
            var show = Small(SessionTexts.EndingsDoneShow(count: stretch.Hidden), new Thickness(8, 4, 8, 4));
            show.Click += (_, _) => Pressed?.Invoke("done:" + stretch.Id);
            rows.Children.Add(show);
        }
        foreach (var row in stretch.Rows)
        {
            if (row.Head is { } over)
                rows.Children.Add(HeadOver(over));
            rows.Children.Add(Row(row));
        }
        stack.Children.Add(Ruled(rows));
        return stack;
    }

    private static TextBlock HeadOver(string text)
    {
        var head = Text(text, 11.5, "MutedBrush", strong: true, condensed: true);
        head.Margin = new Thickness(10, 7, 8, 2);
        return head;
    }

    private StackPanel Fork(EndingsForkBox fork, double width)
    {
        _plain = fork.Decides ? "LineStrongBrush" : "LineBrush";
        _frame.Background = Res(fork.Answers.Count > 0 || !fork.Decides ? "CardBrush" : "RaisedBrush");
        var line = Text(fork.Where + " · " + fork.Tag, 11.5, fork.Decides ? "AmberBrush" : "MutedBrush");
        if (fork.Word is { } word)
        {
            line.Inlines.Add(Run(" · "));
            line.Inlines.Add(Run(word, "AmberBrush", strong: true));
        }
        var words = Stack(Text(fork.Question, fork.Decides ? 15 : 13.5, strong: true, condensed: true), line, fork.Settles is { } settles ? Text(settles, 11.5, "MutedBrush") : null);
        words.VerticalAlignment = VerticalAlignment.Center;
        var glyph = ForkMark(fork.Decides, 24);
        glyph.VerticalAlignment = VerticalAlignment.Center;
        var stack = Stack(Button("fork:" + fork.Fork, Line(glyph, words, StateMark(fork.Now, done: false), 10, new Thickness(fork.Now ? 14 : 10, 7, 10, 7)), fork.Name, fork.Decides ? "RaisedBrush" : null));
        if (fork.Answers.Count == 0)
            return stack;
        var answers = new Grid();
        var beside = width >= 360 && fork.Answers.Count == 2;
        for (var i = 0; i < fork.Answers.Count; i++)
        {
            var side = new Border { BorderBrush = Res("LineBrush"), BorderThickness = beside ? new Thickness(i, 1, 0, 0) : new Thickness(0, 1, 0, 0), Child = Answer(fork.Answers[i]) };
            if (beside)
            {
                answers.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                SetColumn(side, i);
            }
            else
            {
                answers.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                SetRow(side, i);
            }
            answers.Children.Add(side);
        }
        stack.Children.Add(answers);
        return stack;
    }

    private EndingsButton AnswerBox(EndingsAnswerBox answer)
    {
        _plain = answer.Decides ? "LineStrongBrush" : "LineBrush";
        return Answer(answer.Answer);
    }

    private EndingsButton Answer(EndingsAnswer answer)
    {
        var word = Text(answer.Word, 13.5, strong: true);
        var needed = answer.For is null ? null : Text(answer.For, 11, "AmberBrush", strong: true);
        if (needed is not null)
            needed.Margin = new Thickness(0, 2, 0, 0);
        var stack = Stack(Line(answer.Mine == true ? Glyph("\uE73E", 12, "AmberBrush", new Thickness(0, 3, 0, 0)) : null, word, needed, 6, default));
        if (answer.Mine == true)
            stack.Children.Add(Text(SessionTexts.EndingsYourChoice, 11, "MutedBrush", strong: true));
        stack.Children.Add(Text(answer.Text, 12, "MutedBrush"));
        if (answer.Closes is { } closes)
            stack.Children.Add(Closing(closes, 12, answer.Mine == false ? "MutedBrush" : "InkBrush"));
        stack.Padding = new Thickness(10, 7, 10, 8);
        var bar = new Microsoft.UI.Xaml.Shapes.Rectangle { Width = 3, Fill = Res("AmberBrush"), HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false };
        var face = new Grid();
        face.Children.Add(stack);
        face.Children.Add(bar);
        _answers.Add((answer, word, needed, bar));
        return Button("answer:" + answer.Side, face, answer.Name);
    }

    private StackPanel End(EndingsEndBox end)
    {
        _plain = "LineStrongBrush";
        _frame.Background = Res("RaisedBrush");
        var name = Text(end.Title, 17, end.Closed ? "MutedBrush" : "InkBrush", strong: true, condensed: true);
        var words = Stack(name, end.State is { } state ? Text(state, 11.5, end.Closed ? "MutedBrush" : "InkBrush") : null, Text(end.Reward, 11.5, "MutedBrush"));
        return Stack(Row(end.Last), Ruled(Button("end:" + end.Ending, Line(Exit(20, end.Closed ? "MutedBrush" : "AmberBrush"), words, null, 9, new Thickness(10, 7, 10, 8)), end.Name)));
    }

    private static IReadOnlyList<EndingsAnswer> Answers(EndingsBox box) => box is EndingsAnswerBox answer ? [answer.Answer] : box is EndingsForkBox fork ? fork.Answers : [];

    // Everything its words are made of: what choosing an ending changes is left out, since it is only painted.
    private static string Signature(EndingsBox box, double width)
    {
        var said = new List<object?> { box.Key, box.Now, TextScale.Effective };
        void Rows(IEnumerable<EndingsRow> rows)
        {
            foreach (var row in rows)
                said.AddRange([row.Key, row.Step.State, row.Step.Head, row.Head, row.Name]);
        }
        switch (box)
        {
            case EndingsPastBox past:
                said.Add(past.Count);
                said.AddRange(past.Made.Select(m => m.Fork + m.Said));
                break;
            case EndingsPartBox part:
                Rows([part.Row]);
                break;
            case EndingsStretchBox stretch:
                said.AddRange([stretch.Name, stretch.Open, stretch.Done, stretch.Hidden]);
                Rows(stretch.Rows);
                break;
            case EndingsForkBox fork:
                said.AddRange([fork.Name, fork.Answers.Count > 0 && width >= 360]);
                break;
            case EndingsMadeBox made:
                said.Add(made.Name);
                break;
            case EndingsEndBox end:
                said.AddRange([end.Name, end.State]);
                Rows([end.Last]);
                break;
        }
        said.AddRange(Answers(box).Select(a => $"{a.Side}|{a.Text}|{a.Closes}|{a.Mine}"));
        return string.Join('\n', said);
    }
}
