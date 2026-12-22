using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Shturmap.App.Rules;
using Shturmap.Core;
using Shturmap.App.Controls;
using Shturmap.Session;

namespace Shturmap.App;

// A story chapter's endings in Quests (owner, 2026-12-22, from the endings mock-up; docs/QUESTVIEW.md §21): for a chapter with
// several endings and for each of its parts the middle shows the ways to them in place of the web.
public sealed partial class MainWindow
{
    // The ways through the chapter the middle shows, and what they were last made of; null for every other quest.
    private StoryPath? _endings;
    private object? _endingsOf;

    // The part's row clicked last: a part that goes on behind a decision stands in the graph twice.
    private string? _endingsRow;

    private void InstallEndings() => EndingsPane.Pressed += OnEndingsPressed;

    // Another game mode: nothing chosen, nothing unfolded.
    private void ForgetEndings()
    {
        (_endings, _endingsOf, _endingsRow) = (null, null, null);
        EndingsPane.Forget();
    }

    // The chapter's ways for the chosen quest: its own chapter's, or of another chapter's part that stands in the graph
    // drawn, that graph's.
    private void MakeEndings(SessionSnapshot s)
    {
        if (s.Data is not { } data)
            return;
        // An ending's way stays while other quests are shown, as every answer does.
        var chapter = (_questAsk is { Question: QuestQuestion.Ending } to ? to.QuestId : null) ?? StoryPath.ChapterOf(data, _questChosen)
            ?? (_questChosen is { } quest && _endings?.Words.Titles.ContainsKey(quest) == true ? _endings.Endings.Chapter : null);
        var of = chapter is null ? null : (object)(data, s.Quests, s.Story, chapter, UiLanguage.Code);
        if (of is not null && Equals(of, _endingsOf))
            return;
        _endingsOf = of;
        var was = _endings;
        _endings = StoryPath.Of(data, s.Story, s.Quests, chapter);
        if (_questsChosen && EndingsGraph.NowClosed(was, _endings) is { } closed)
            SayEndings(closed, "endings-closed");
    }

    private void ShowEndings(bool shown, bool motion)
    {
        var came = shown && EndingsPane.Visibility == Visibility.Collapsed;
        EndingsPane.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        if (!shown || _endings is not { } path)
            return;
        EndingsPane.Motion = QuestsMotion;
        EndingsPane.Show(path, EndingLit, EndingsShown(path), motion && !came);
    }

    // The ending whose way is lit: the one the list answers for.
    private string? EndingLit => _questAsk is { Question: QuestQuestion.Ending } ask ? ask.Ending : null;

    // What the details show, as the graph names it: the step open in them, else a part's row, or for the part a decision is
    // made in, the decision.
    private string? EndingsShown(StoryPath path)
    {
        if (_paneSteps is [.., { Key: CardKey.Ending { Key: var at } }])
            return at;
        return (_paneSteps is [.., { Key: CardKey.Quest { Id: var step } }] && path.Words.Titles.ContainsKey(step) ? step : _questChosen) is not { } quest ? null
            : path.Words.Forks.FirstOrDefault(f => f.Value.Part == quest).Key is { } fork ? "fork:" + fork
            : _endingsRow is { } row && row.TrimEnd('+') == "part:" + quest ? row : "part:" + quest;
    }

    // Something above the graph, in it or in the list clicked.
    private void OnEndingsPressed(string key)
    {
        if (_endings is not { } path || _snapshot is not { } s)
            return;
        var id = key[(key.IndexOf(':') + 1)..];
        if (key == EndingsHeadView.All || key == "card:" + EndingLit && EndingsShown(path) == "end:" + id)
            ClearAnswer("endings");
        else if (key.StartsWith("card:", StringComparison.Ordinal) || key.StartsWith("end:", StringComparison.Ordinal))
            ShowEnding(path, id);
        else if (key.StartsWith("fork:", StringComparison.Ordinal))
            ShowDecision(path, key);
        else
        {
            var part = id.TrimEnd('+');
            _endingsRow = key;
            if (part != _questChosen)
                ShowInPane(part, "tile");
            else
            {
                _paneSteps.Clear();
                UpdateQuests(s, fromPlayer: true);
            }
        }
    }

    // An ending, a decision or a part clicked in the details: a part is a step after what stands there.
    private void OnEndingsDetailPressed(string key)
    {
        if (_endings is not { } path)
            return;
        if (key.StartsWith("part:", StringComparison.Ordinal))
        {
            Step(new CardKey.Quest(key[5..]), "chip");
            return;
        }
        if (key.StartsWith("fork:", StringComparison.Ordinal))
        {
            ShowDecision(path, key);
            if (_questsChosen)
                EndingsPane.Bring(key);
            return;
        }
        ShowEnding(path, key[4..]);
        if (!_questsChosen)
            SetQuests(true, "details");
    }

    // An ending chosen: its way lit, the list's answer and its details.
    private void ShowEnding(StoryPath path, string ending)
    {
        var chapter = path.Endings.Chapter;
        var chosen = EndingLit != ending;
        _cards.CloseAll();
        EndingSteps(path, "end:" + ending);
        if (!chosen)
        {
            _questChosen = chapter;
            if (_snapshot is { } s)
                ShowPanes(s);
            return;
        }
        Ask(QuestAsk.To(chapter, ending), "endings");
        if (_questAnswer is { } answer)
            SayEndings(EndingsGraph.Sentences(answer.Title, answer.Count), "endings-way");
        // Every way is back for a closed one: into view with the decision that closed it.
        if (path.ClosedBy(ending) is { } by)
            EndingsPane.Bring("fork:" + by.Fork);
    }

    // A decision's details: a step of the chapter, or of the ending whose way is lit.
    private void ShowDecision(StoryPath path, string key)
    {
        if (_snapshot is not { } s)
            return;
        _cards.CloseAll();
        _questChosen = path.Endings.Chapter;
        if (EndingLit is { } ending)
            EndingSteps(path, "end:" + ending, key);
        else
            EndingSteps(path, key);
        ShowPanes(s);
    }

    // A polite word to a screen reader.
    private void SayEndings(string text, string id) =>
        (FrameworkElementAutomationPeer.FromElement(EndingsPane.Scroll) ?? FrameworkElementAutomationPeer.CreatePeerForElement(EndingsPane.Scroll))
            ?.RaiseNotificationEvent(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, text, id);

    private void EndingSteps(StoryPath path, params string[] keys)
    {
        Study.Ui("pane.step", ("key", keys[^1]), ("how", "endings"));
        AppLog.Info($"Quest details: {string.Join(" then ", keys)}");
        _paneSteps.Clear();
        _paneSteps.AddRange(keys.Select(k => ((CardKey)new CardKey.Ending(path.Endings.Chapter, k), EndingsDetails.NameOf(path, k))));
    }

    // The way to an ending over: its details, and what was opened from them, go with it.
    private void LeaveEnding()
    {
        if (_paneSteps is [{ Key: CardKey.Ending { Key: var at } }, ..] && at.StartsWith("end:", StringComparison.Ordinal))
            _paneSteps.Clear();
    }
}
