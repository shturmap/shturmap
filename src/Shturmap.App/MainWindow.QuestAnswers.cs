using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Shturmap.App.Controls;
using Shturmap.Core;
using Shturmap.Data.TarkovDev;
using Shturmap.Map;
using Shturmap.Session;

namespace Shturmap.App;

// The quest view's answers (owner, 2026-12-18, from the quests mock-up v4; docs/QUESTVIEW.md §3, §6, §12): a question
// turns the list into its complete answer, independent of every filter, with its header fixed above it; the middle shows
// the goal graph where the answer branches or joins, else says it is a straight line over the small web; the map menu.
public sealed partial class MainWindow
{
    // The question asked and its answer; both stay until Clear answer, Esc or another question, across Plan, the desk and
    // raids while the game mode stays (§2, *View memory*).
    private QuestAsk? _questAsk;
    private QuestAnswer? _questAnswer;
    private bool _questLaterShown;
    private bool _questDoneShown;
    private object? _questAnswerOf;
    private bool _questHeaderShown;

    // A new question scrolls the graph to its first steps.
    private bool _questGraphTop;

    // What the middle's head was last made of.
    private object? _questMiddleOf;

    // What the map menu was last made of, and whether the window is setting its choice.
    private object? _questMapsOf;
    private bool _questMapSetting;

    /// <summary>A question asked (§6): it chooses the quest it is about and replaces any answer.</summary>
    private void Ask(QuestAsk ask, string how)
    {
        if (_snapshot is not { Data: { } data } s || !data.Tasks.ContainsKey(ask.QuestId))
            return;
        Study.Ui("quests.ask", ("question", ask.Question), ("quest", ask.QuestId), ("how", how));
        AppLog.Info($"Quest view: {ask.Question} asked for {ask.QuestId} ({how})");
        _questAsk = ask;
        (_questLaterShown, _questDoneShown) = (false, false);
        if (ask.Question != QuestQuestion.Ending)
            LeaveEnding();
        _questChosen = ask.QuestId;
        _questGraphTop = true;
        QuestListRows.Scroll.ChangeView(null, 0, null, disableAnimation: true);
        UpdateQuests(s, fromPlayer: true);
    }

    /// <summary>Clear answer or Esc: the list goes back to its filters and search, which stayed set (§6).</summary>
    private void ClearAnswer(string how)
    {
        if (_questAsk is null)
            return;
        Study.Ui("quests.answer.clear", ("how", how));
        AppLog.Info($"Quest view: answer cleared ({how})");
        _questAsk = null;
        _questAnswer = null;
        _questAnswerOf = null;
        LeaveEnding();
        if (_snapshot is { } s)
            UpdateQuests(s, fromPlayer: true);
    }

    // Show {n} later quests / Hide later quests (§6, *What a quest opens*).
    private void ToggleLater()
    {
        _questLaterShown = !_questLaterShown;
        Study.Ui("quests.answer.later", ("shown", _questLaterShown));
        if (_snapshot is { } s)
            UpdateQuests(s, fromPlayer: true);
    }

    // {n} done, hidden · Show / {n} done · Fold (§6, *Done quests folded*).
    private void ToggleDone()
    {
        _questDoneShown = !_questDoneShown;
        Study.Ui("quests.answer.done", ("shown", _questDoneShown));
        if (_snapshot is { } s)
            UpdateQuests(s, fromPlayer: true);
    }

    // The answer made again when the question, the data, the states or what is unfolded changed; a live update recomputes
    // it and keeps the chosen quest, even one that has just left it (§6, *Changing answers*).
    private void MakeAnswer(SessionSnapshot s)
    {
        if (_questAsk is not { } ask || s.Data is not { } data)
        {
            _questAnswer = null;
            _questAnswerOf = null;
            return;
        }
        var of = (ask, data, s.Quests, s.Story, _questLaterShown, _questDoneShown, UiLanguage.Code);
        if (_questAnswer is not null && Equals(_questAnswerOf, of))
            return;
        _questAnswerOf = of;
        _questAnswer = QuestAnswers.Build(data, s.Quests, ask, _questLaterShown, _questDoneShown, s.Story);
        if (_questAnswer is null)
            _questAsk = null;
    }

    private void OnQuestAskNeeds(object sender, RoutedEventArgs e)
    {
        if (_questChosen is { } quest)
            Ask(QuestAsk.Needs(quest), "rail");
    }

    private void OnQuestAskOpens(object sender, RoutedEventArgs e)
    {
        if (_questChosen is { } quest)
            Ask(QuestAsk.Opens(quest), "rail");
    }

    private void OnQuestClearAnswer(object sender, RoutedEventArgs e) => ClearAnswer("button");

    // ---- the header ----

    // The answer's header above the list: its title and count; it fades in from 6 DIP below and out where it stands (§12).
    private void ShowAnswerHeader(bool motion)
    {
        if (_questAnswer is { } answer)
        {
            QuestAnswerTitle.Text = answer.Title;
            QuestAnswerCount.Text = answer.Count;
        }
        var shown = _questAnswer is not null;
        if (shown == _questHeaderShown)
            return;
        _questHeaderShown = shown;
        if (shown)
        {
            QuestAnswerHeader.Visibility = Visibility.Visible;
            if (!motion)
            {
                QuestMotion.Settle(QuestAnswerHeader);
                return;
            }
            QuestMotion.Stop(QuestAnswerHeader);
            QuestMotion.Shift(QuestAnswerHeader).Y = 6;
            QuestAnswerHeader.Opacity = 0;
            QuestMotion.Run(QuestAnswerHeader, null, 0, 1, 180, QuestMotion.Out, delay: 60);
            return;
        }
        if (!motion)
        {
            QuestMotion.Settle(QuestAnswerHeader);
            QuestAnswerHeader.Visibility = Visibility.Collapsed;
            return;
        }
        QuestMotion.Run(QuestAnswerHeader, null, null, 0, 150, QuestMotion.Out, done: () =>
        {
            if (!_questHeaderShown)
            {
                QuestAnswerHeader.Visibility = Visibility.Collapsed;
                QuestMotion.Settle(QuestAnswerHeader);
            }
        });
    }

    // ---- the middle's head ----

    // Over the goal graph: THE GOAL GRAPH, its title, the longest remaining chain and its line, the note where a state
    // need is in it, and the done quests' button with First steps and Go to goal →. Over a straight line: NO GRAPH NEEDED,
    // its title and what it says of the small web below (§6).
    private void ShowMiddleHead()
    {
        if (_questAnswer is not { Graph: var graph, Ask.Question: not QuestQuestion.Ending } || _snapshot?.Data is not { } data)
        {
            QuestMiddleHead.Children.Clear();
            QuestMiddleHead.Visibility = Visibility.Collapsed;
            _questMiddleOf = null;
            return;
        }
        // Made again only when what it says changed, so a focused link keeps its focus through a live update.
        // Below 1100 DIP the head gives the graph room: its eyebrow and its notes give way (build ruling, 2026-12-18).
        var compact = Content is FrameworkElement { ActualWidth: > 0 and < 1100 };
        var of = (graph.Title, graph.Straight, graph.Count, graph.Chain, graph.StateNeeds, graph.DoneHidden, graph.DoneCount, graph.Goal, _questChosen, UiLanguage.Code, compact);
        if (Equals(of, _questMiddleOf))
            return;
        _questMiddleOf = of;
        QuestMiddleHead.Children.Clear();
        QuestMiddleHead.Visibility = Visibility.Visible;
        TextBlock Words(string text, string style, string? brush = null)
        {
            var words = new TextBlock { Text = text, Style = (Style)Application.Current.Resources[style], TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0) };
            if (brush is not null)
                words.Foreground = Resource(brush);
            return words;
        }
        var chosen = _questChosen is { } quest ? Session.QuestList.NameOf(data, quest, _snapshot?.Story) : "";
        if (graph.Straight)
        {
            QuestMiddleHead.Children.Add(Words(Caps.Of(ViewTexts.QuestsNoGraphEyebrow), "EyebrowText"));
            QuestMiddleHead.Children.Add(Words(graph.Count <= 1 ? ViewTexts.QuestsOneQuestTitle : ViewTexts.QuestsStraightTitle, "TitleText"));
            QuestMiddleHead.Children.Add(Words(graph.Count <= 1 ? ViewTexts.QuestsOneQuestWords(quest: chosen) : ViewTexts.QuestsStraightWords(count: graph.Count, quest: chosen),
                "NoteText"));
            return;
        }
        if (!compact)
            QuestMiddleHead.Children.Add(Words(Caps.Of(ViewTexts.QuestsGraphEyebrow), "EyebrowText"));
        QuestMiddleHead.Children.Add(Words(graph.Title, "TitleText"));
        var chain = Words(ViewTexts.QuestsChainLine(count: graph.Chain), "StatusText", "AmberBrush");
        chain.CharacterSpacing = 0;
        chain.HorizontalAlignment = HorizontalAlignment.Left;
        chain.Margin = new Thickness(0, 4, 0, 0);
        QuestMiddleHead.Children.Add(chain);
        if (!compact)
            QuestMiddleHead.Children.Add(Words(ViewTexts.QuestsChainNote, "NoteText"));
        if (graph.StateNeeds && !compact)
            QuestMiddleHead.Children.Add(Words(ViewTexts.QuestsStateNeedNote, "NoteText"));

        var controls = new WrapRow { HorizontalSpacing = 14, VerticalSpacing = 6, Margin = new Thickness(0, 4, 0, 0) };
        if (graph.DoneCount > 0)
        {
            var done = new Button
            {
                Padding = new Thickness(10, 7, 10, 7),
                FontSize = 12.5,
                BorderBrush = Resource("LineStrongBrush"),
                Content = new TextBlock
                {
                    Text = _questDoneShown ? ViewTexts.QuestsDoneFold(count: graph.DoneCount) : ViewTexts.QuestsDoneHidden(count: graph.DoneHidden),
                    TextWrapping = TextWrapping.Wrap, TextLineBounds = TextLineBounds.Tight,
                },
            };
            done.Click += (_, _) => ToggleDone();
            controls.Children.Add(done);
        }
        controls.Children.Add(Link(ViewTexts.QuestsFirstSteps, () =>
        {
            Study.Ui("quests.graph.first");
            QuestWebPane.FirstSteps();
        }));
        var goal = graph.Goal;
        controls.Children.Add(Link(_questAnswer.Ask.Question == QuestQuestion.Opens ? ViewTexts.QuestsGoToChosen : ViewTexts.QuestsGoToGoal, () =>
        {
            Study.Ui("quests.graph.goal");
            QuestWebPane.GoTo(goal);
        }));
        QuestMiddleHead.Children.Add(controls);
    }

    // A text link in today's link style: Amber words.
    private HyperlinkButton Link(string words, Action click)
    {
        var link = new HyperlinkButton
        {
            Padding = new Thickness(0, 3, 0, 3),
            VerticalAlignment = VerticalAlignment.Center,
            Content = new TextBlock { Text = words, FontSize = 12.5, Foreground = Resource("AmberBrush"), TextWrapping = TextWrapping.Wrap },
        };
        link.Click += (_, _) => click();
        return link;
    }

    // ---- the map menu ----

    // All maps and every map an objective names, in the data's language (§3); the menu shows the filter's map.
    private void ShowQuestMapMenu(GameData data)
    {
        var of = (data, UiLanguage.Code);
        _questMapSetting = true;
        try
        {
            if (!Equals(of, _questMapsOf))
            {
                _questMapsOf = of;
                QuestMapMenu.Items.Clear();
                QuestMapMenu.Items.Add(new ComboBoxItem { Content = ViewTexts.QuestsAllMaps, Tag = "" });
                foreach (var map in Session.QuestList.Maps(data))
                    QuestMapMenu.Items.Add(new ComboBoxItem { Content = map.Name, Tag = map.Key });
            }
            var wanted = _questFilter.Map ?? "";
            var item = QuestMapMenu.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == wanted) ?? QuestMapMenu.Items.OfType<ComboBoxItem>().FirstOrDefault();
            if (!ReferenceEquals(QuestMapMenu.SelectedItem, item))
                QuestMapMenu.SelectedItem = item;
        }
        finally
        {
            _questMapSetting = false;
        }
    }

    private void OnQuestMapPicked(object sender, SelectionChangedEventArgs e)
    {
        if (_questMapSetting || QuestMapMenu.SelectedItem is not ComboBoxItem { Tag: string key })
            return;
        var map = key.Length == 0 ? null : key;
        if (map == _questFilter.Map)
            return;
        Study.Ui("quests.map", ("map", map ?? "all"));
        SetQuestFilter(_questFilter.WithMap(map));
    }

    // ---- the chosen map in the middle ----

    // The map the middle shows and the quests drawn on it, while a map is chosen.
    private (string Map, string Quests)? _questMapOf;

    /// <summary>
    /// With a map chosen in the map menu and no answer showing, the middle shows that map (§3, "the middle keeps the
    /// map"; build ruling, 2026-12-18): today's map view of it, its shown quests' objectives drawn as Plan draws its
    /// quests', in the middle's room beside the details; choosing a quest keeps it. Otherwise the web, and the map of
    /// the player's own comes back when the view goes.
    /// </summary>
    private async void ShowQuestMap(SessionSnapshot s)
    {
        var wanted = _questsChosen && _questAsk is null && _questFilter.Map is { } key && s.Data is { } data
            ? Session.QuestList.Maps(data).FirstOrDefault(m => m.Key == key) : null;
        if (wanted is null || s.Data is not { } shownData || _questsList is not { } list)
        {
            if (_questMapOf is null)
                return;
            _questMapOf = null;
            QuestMapRoom(false);
            EndPreview(restore: true);
            return;
        }
        QuestMapRoom(true);
        var quests = list.Matching.Order(StringComparer.Ordinal).ToList();
        var of = (wanted.NormalizedName, string.Join(' ', quests));
        if (_questMapOf == of && _previewing == wanted.NormalizedName)
        {
            ShowOnMap();
            return;
        }
        _questMapOf = of;
        if (shownData.MapByNormalizedName(wanted.NormalizedName) is not { } map || shownData.DefinitionFor(wanted.NormalizedName) is not { } definition
            || _session.Artwork is null)
            return;
        var fresh = _previewing != wanted.NormalizedName;
        if (_previewing is null)
            _restoreView = Map.HasView ? Map.View : null;
        _previewing = wanted.NormalizedName;
        HoldFollow();
        var artwork = await ArtworkFor(definition, map.Name);
        if (_previewing != wanted.NormalizedName)
            return;
        var content = MapContentBuilder.Build(shownData, map.Id, quests, s.Done);
        Map.SetScene(new MapScene(definition, artwork, artwork is null ? TilesFor(definition, map.Name) : null)
            { Markers = content.Markers, Zones = content.Zones, Containers = content.Containers, Held = HeldOnMap(s) });
        ShowOnMap();
        Map.Redraw();
        _scenes.Forget();
        if (fresh)
            Map.FitMap();
        AppLog.Info($"Quest view: {wanted.NormalizedName} in the middle with {quests.Count} quests' objectives");
    }

    // The middle gives the map its room: the web goes, the panel lets the map through there, and the map takes the
    // middle's place beside the details and under the search.
    private void QuestMapRoom(bool map)
    {
        QuestPanel.Background = map ? null : Resource("GroundBrush");
        QuestGrain.Opacity = map ? 0 : 1;
        QuestWebPane.Visibility = map ? Visibility.Collapsed : Visibility.Visible;
        var stacked = Content is FrameworkElement { ActualWidth: > 0 and < 1100 };
        var room = map ? new Thickness(0, QuestHeader.ActualHeight + QuestBody.Margin.Top, stacked ? 0 : QuestDetailsColumn.ActualWidth,
            stacked ? QuestDetailsRow.ActualHeight : 0) : new Thickness(0);
        if (Map.Margin != room)
            Map.Margin = room;
    }
}
