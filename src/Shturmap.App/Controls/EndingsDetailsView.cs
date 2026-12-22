using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.Session;
using static Shturmap.App.Controls.EndingsPieces;

namespace Shturmap.App.Controls;

/// <summary>
/// An ending or a decision in the pane at the right (docs/QUESTVIEW.md §21, <i>The details</i>): a step of its chapter, in the
/// look of every quest's details. What a click on an ending, a decision or a part shows is the window's.
/// </summary>
public sealed partial class EndingsDetailsView : UserControl
{
    private readonly ScrollViewer _scroller = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalScrollMode = ScrollMode.Disabled, IsTabStop = true };
    private readonly StackPanel _body = new() { Padding = new Thickness(14, 12, 14, 20), Spacing = 16, MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Left };

    public EndingsDetailsView(EndingsStep step)
    {
        FontFamily = (FontFamily)Application.Current.Resources["UiFont"];
        Foreground = Res("InkBrush");
        _scroller.Content = _body;
        _scroller.SizeChanged += (_, _) => _body.Width = Math.Min(_body.MaxWidth, _scroller.ActualWidth);
        Content = _scroller;
        Show(step);
    }

    public ScrollViewer Scroll => _scroller;

    /// <summary>An ending, a decision or a part clicked, by the key the graph gives it.</summary>
    public event Action<string>? Pressed;

    /// <summary>The same step with what changed, where it stands.</summary>
    public void Show(EndingsStep step)
    {
        // The focus onto the scroller while its row is made again, so it doesn't fall to another pane.
        if (XamlRoot is { } root && Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(root) is EndingsButton { Action: var action } focused && IsMine(focused))
        {
            _scroller.Focus(FocusState.Programmatic);
            Fill(step);
            DispatcherQueue.TryEnqueue(() => Buttons.FirstOrDefault(b => b.Action == action)?.Focus(FocusState.Programmatic));
            return;
        }
        Fill(step);
    }

    private readonly List<EndingsButton> _buttons = [];

    internal IReadOnlyList<EndingsButton> Buttons => _buttons;

    private bool IsMine(EndingsButton button) => _buttons.Contains(button);

    private void Fill(EndingsStep step)
    {
        _buttons.Clear();
        _body.Children.Clear();
        AutomationProperties.SetName(_scroller, step.Name);
        var make = new EndingsSections(key => Pressed?.Invoke(key), _buttons);
        _body.Children.Add(Head(step));
        foreach (var part in step switch { EndingDetails ending => make.Ending(ending), DecisionDetails decision => make.Decision(decision), _ => [] })
            _body.Children.Add(part);
        var foot = new StackPanel { Spacing = 4 };
        if (Rules.OutsideLink.Wiki(step.WikiLink) is { } page)
        {
            var link = new HyperlinkButton
            {
                NavigateUri = page, Padding = new Thickness(0),
                Content = new TextBlock { Text = ViewTexts.QuestCardWikiPage, Style = (Style)Application.Current.Resources["StatusText"], FontSize = 11, Foreground = Res("AmberBrush") },
            };
            ToolTipService.SetToolTip(link, ViewTexts.QuestCardWikiTip);
            foot.Children.Add(link);
        }
        foot.Children.Add(EndingsSections.Note(step.Credit));
        _body.Children.Add(foot);
    }

    // As every quest's: the book, what it is, the mark and the name, how to get there; the state under them.
    private static StackPanel Head(EndingsStep step)
    {
        var words = new StackPanel { Spacing = 1 };
        words.Children.Add(new TextBlock { Text = Caps.Of(step.Eyebrow), Style = (Style)Application.Current.Resources["EyebrowText"], Margin = default, TextWrapping = TextWrapping.Wrap });
        var name = new TextBlock { Text = step.Name, Style = (Style)Application.Current.Resources["TitleText"] };
        var mark = step is DecisionDetails decision ? ForkMark(decision.Decides, 20) : Exit(16);
        mark.Margin = new Thickness(0, step is DecisionDetails ? 1 : 3, 0, 0);
        words.Children.Add(Line(mark, name, null, 7, default));
        words.Children.Add(EndingsSections.Note(step.Under));
        var head = Line(new Picture { Glyph = "\uE736", Size = 42, VerticalAlignment = VerticalAlignment.Top }, words, null, 10, default);
        var state = new TextBlock
        {
            Text = Caps.Of(step.State), Style = (Style)Application.Current.Resources["StatusText"], Foreground = Res(step.Lit ? "AmberBrush" : "MutedBrush"), TextWrapping = TextWrapping.Wrap,
        };
        return new StackPanel { Spacing = 6, Children = { head, state } };
    }
}

/// <summary>The sections about endings and decisions in the details: of an ending, a decision, their chapter or one of its
/// parts.</summary>
/// <param name="pressed">An ending, a decision or a part clicked.</param>
/// <param name="buttons">Takes every button made.</param>
internal sealed class EndingsSections(Action<string> pressed, List<EndingsButton> buttons)
{
    public IEnumerable<UIElement> Ending(EndingDetails ending)
    {
        if (ending.Closed is { } closed)
            yield return Box(null, closed, lit: false);
        yield return Section(ViewTexts.EndingsHappens, Text(ending.Happens, 14));
        yield return Section(ViewTexts.EndingsMeans, [.. ending.Means.Select(m => Bullet(m)), Sub(ViewTexts.EndingsWithEvery), .. ending.Every.Select(m => Bullet(m))]);
        yield return Section(ViewTexts.EndingsGet, [.. ending.Money is { } money ? [Bullet(money, "AmberBrush", strong: true)] : Array.Empty<UIElement>(), .. ending.Gets.Select(g => Bullet(g)), Note(ending.Keepsakes)]);
        yield return Section(ViewTexts.EndingsDecisions, [.. ending.Decisions.Select((d, i) => Row(d, first: i == 0))]);
        yield return Section(ViewTexts.EndingsWayOut, [Text(ending.WayOut, 14), .. ending.Hours is { } hours ? [Note(hours)] : Array.Empty<UIElement>()]);
        if (ending.After.Count > 0)
            yield return Section(ending.AfterHead, Chips(ending.After.Select(Chip)));
    }

    public IEnumerable<UIElement> Decision(DecisionDetails decision)
    {
        yield return Box(decision.Tag, decision.About, decision.Decides);
        yield return Section(decision.AnswersHead, [.. decision.Answers.Select(Answer)]);
        if (decision.Note is { } note)
            yield return Note(note);
        yield return Section(ViewTexts.EndingsInPart, Chips([Chip(decision.Part)]));
    }

    /// <summary>The ways to end a chapter, before its parts.</summary>
    public UIElement Chapter(IReadOnlyList<ChapterEnding> endings) => Section(ViewTexts.EndingsWays(count: endings.Count),
        [Note(ViewTexts.EndingsWaysLine(count: endings.Count)), .. endings.Select((e, i) => Row(e, first: i == 0)), Note(ViewTexts.EndingsWaysFinal)]);

    /// <summary>What stands over a part's objectives: the decision made in it, and what is peculiar about it.</summary>
    public IEnumerable<UIElement> BeforeObjectives(EndingsInDetails part)
    {
        if (part.Decision is { } decision)
            yield return Section(ViewTexts.EndingsDecisionHere, Chips([Chip("fork:" + decision.Fork, ForkMark(decision.Decides, 18), decision.Question, null, decision.Said)]));
        if (part.Note is { } note)
            yield return Box(null, note, lit: false);
    }

    /// <summary>The endings a part is on the way to.</summary>
    public UIElement OnTheWay(IReadOnlyList<EndingsLead> endings) => Section(ViewTexts.EndingsOnWay,
        endings.Count == 0 ? Note(ViewTexts.EndingsOnNoWay) : Chips(endings.Select(e => Chip("end:" + e.Ending, Exit(14, e.Closed ? "MutedBrush" : "AmberBrush"), e.Name, e.State, e.Said))));

    public static TextBlock Note(string text) => new() { Text = text, Style = (Style)Application.Current.Resources["NoteText"] };

    private static StackPanel Section(string head, params UIElement[] parts)
    {
        var section = new StackPanel { Spacing = 4 };
        section.Children.Add(new TextBlock { Text = Caps.Of(head), Style = (Style)Application.Current.Resources["EyebrowText"], Margin = new Thickness(0, 0, 0, 2), TextWrapping = TextWrapping.Wrap });
        foreach (var part in parts)
            section.Children.Add(part);
        return section;
    }

    private static TextBlock Sub(string text)
    {
        var sub = Text(text, 11.5, "MutedBrush", strong: true, condensed: true);
        sub.Margin = new Thickness(0, 5, 0, 0);
        return sub;
    }

    private static Grid Bullet(string text, string brush = "InkBrush", bool strong = false, double size = 14)
    {
        var dash = new Rectangle { Width = 5, Height = 1.5, Fill = Res("MutedBrush"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, size * TextScale.Effective * 0.52, 0, 0) };
        return Line(dash, Text(text, size, brush, strong), null, 7, default);
    }

    // What a decision decides, what closed an ending, what is peculiar about a part.
    private static Border Box(string? head, string text, bool lit)
    {
        var words = new StackPanel { Spacing = 2 };
        if (head is not null)
            words.Children.Add(new TextBlock { Text = Caps.Of(head), Style = (Style)Application.Current.Resources["EyebrowText"], Margin = default, Foreground = Res("InkBrush"), TextWrapping = TextWrapping.Wrap });
        words.Children.Add(Text(text, 13));
        return new Border { Background = Res("CardBrush"), BorderBrush = Res(lit ? "AmberBrush" : "LineStrongBrush"), BorderThickness = new Thickness(3, 0, 0, 0), Padding = new Thickness(10, 8, 10, 8), Child = words };
    }

    private EndingsButton Button(string key, UIElement content, string name)
    {
        var button = new EndingsButton(key, content, name);
        button.Click += (_, _) => pressed(key);
        buttons.Add(button);
        return button;
    }

    // Over the section's whole width and a little more, a Line rule between two.
    private static Border Ruled(EndingsButton button, bool first) => new()
    {
        BorderBrush = Res("LineBrush"), BorderThickness = new Thickness(0, first ? 0 : 1, 0, 0), Margin = new Thickness(-8, first ? 0 : -4, -8, 0), Child = button,
    };

    private Border Row(EndingsDecision decision, bool first)
    {
        var words = Stack(Text(decision.Question, 13.5, strong: true), Text(decision.Line, 12.5, decision.Against ? "InkBrush" : "MutedBrush"));
        return Ruled(Button("fork:" + decision.Fork, Line(ForkMark(decision.Decides, 23, quiet: decision.Done), words, StateMark(false, decision.Done), 10, new Thickness(8, 6, 8, 6)), decision.Said), first);
    }

    private Border Row(ChapterEnding ending, bool first)
    {
        var (lead, quiet) = (ending.Lead, ending.Lead.Closed ? "MutedBrush" : "InkBrush");
        var name = Line(null, Text(lead.Name, 16, quiet, strong: true, condensed: true), Text(lead.State, 12, "MutedBrush"), 8, default);
        var words = Stack(name, Text(lead.Short, 13, quiet), Text(ending.How, 12, "MutedBrush"), Text(ending.Reward, 12, "MutedBrush"));
        var glyph = Exit(16, lead.Closed ? "MutedBrush" : "AmberBrush");
        glyph.Margin = new Thickness(0, 3, 0, 0);
        return Ruled(Button("end:" + lead.Ending, Line(glyph, words, null, 10, new Thickness(8, 6, 8, 6)), EndingsGraph.Sentences(lead.Said, ending.How, ending.Reward)), first);
    }

    private Border Answer(DecisionAnswer answer)
    {
        // The answer not given steps back, and what it would have led to with it.
        var ink = answer.Mine == false ? "MutedBrush" : "InkBrush";
        var word = Text(answer.Word, 15, ink, strong: true, condensed: true);
        var body = new StackPanel { Spacing = 2 };
        body.Children.Add(answer.Mine == true ? Line(Glyph("\uE73E", 12, "AmberBrush", new Thickness(0, 4, 0, 0)), word, Text(ViewTexts.EndingsYours, 12, "MutedBrush"), 6, default) : word);
        foreach (var line in answer.Lines)
            body.Children.Add(answer.Lines.Count > 1 ? Bullet(line, ink, size: 13) : Text(line, 13, ink));
        if (answer.Leads.Count > 0)
        {
            var leads = Text(ViewTexts.EndingsLeadsTo, 13, "MutedBrush");
            leads.Margin = new Thickness(0, 3, 0, 0);
            body.Children.Add(leads);
        }
        foreach (var lead in answer.Leads)
        {
            var name = Text("", 13, ink);
            name.Inlines.Add(Run(lead.Name, strong: true));
            name.Inlines.Add(Run(" · " + lead.Short));
            var glyph = Exit(14, lead.Closed ? "MutedBrush" : "AmberBrush");
            var row = Button("end:" + lead.Ending, Line(glyph, name, Text(lead.State, 11.5, "MutedBrush"), 8, new Thickness(6, 4, 6, 4)), lead.Said);
            row.Margin = new Thickness(-6, 0, -6, 0);
            body.Children.Add(row);
        }
        if (answer.Closes is { } closes)
            body.Children.Add(Text(closes, 13, ink, strong: true));
        return new Border
        {
            Background = Res(answer.Mine == true ? "RaisedBrush" : "CardBrush"), BorderBrush = Res(answer.Mine == true ? "LineStrongBrush" : "LineBrush"), BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 4), Child = body,
        };
    }

    private static WrapRow Chips(IEnumerable<UIElement> chips)
    {
        var row = new WrapRow { HorizontalSpacing = 6, VerticalSpacing = 6 };
        foreach (var chip in chips)
            row.Children.Add(chip);
        return row;
    }

    private Button Chip(EndingsPart part) => Chip("part:" + part.Part,
        new KindGlyph { Kind = part.Kind, Brush = Res(part.Done ? "MutedBrush" : "AmberBrush"), VerticalAlignment = VerticalAlignment.Center }, part.Title, part.Number, part.Said);

    // As the details' quest chips: Raised in a LineStrong frame.
    private Button Chip(string key, FrameworkElement glyph, string text, string? more, string said)
    {
        glyph.VerticalAlignment = VerticalAlignment.Center;
        var words = Text(text, 13);
        (words.VerticalAlignment, words.TextLineBounds) = (VerticalAlignment.Center, TextLineBounds.Tight);
        var line = Line(glyph, words, string.IsNullOrEmpty(more) ? null : Text(more, 11.5, "MutedBrush"), 6, default);
        if (line.Children[^1] is TextBlock end)
            (end.VerticalAlignment, end.TextLineBounds) = (VerticalAlignment.Center, TextLineBounds.Tight);
        var chip = new Button { MinHeight = 26, Padding = new Thickness(8, 2, 8, 2), Background = Res("RaisedBrush"), BorderBrush = Res("LineStrongBrush"), BorderThickness = new Thickness(1), Content = line };
        AutomationProperties.SetName(chip, said);
        chip.Click += (_, _) => pressed(key);
        return chip;
    }
}
