using Microsoft.UI.Xaml;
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
        _endings = StoryPath.Of(data, s.Story, s.Quests, chapter);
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

    // What the details show, as the graph names it: a part's row, or for the part a decision is made in, the decision.
    private string? EndingsShown(StoryPath path) =>
        _questChosen is not { } quest ? null
        : path.Words.Forks.FirstOrDefault(f => f.Value.Part == quest).Key is { } fork ? "fork:" + fork
        : _endingsRow is { } row && row.TrimEnd('+') == "part:" + quest ? row : "part:" + quest;

    private void OnEndingsPressed(string key)
    {
        if (_endings is not { } path || _snapshot is not { } s)
            return;
        var id = key[(key.IndexOf(':') + 1)..];
        if (key == EndingsHeadView.All || key == "card:" + EndingLit)
        {
            ClearAnswer("endings");
            return;
        }
        if (key.StartsWith("card:", StringComparison.Ordinal) || key.StartsWith("end:", StringComparison.Ordinal))
        {
            if (EndingLit != id)
                Ask(QuestAsk.To(path.Endings.Chapter, id), "endings");
            // Every way is back for a closed one: into view with the decision that closed it.
            if (path.ClosedBy(id) is { } by)
                EndingsPane.Bring("fork:" + by.Fork);
            return;
        }
        var part = key.StartsWith("fork:", StringComparison.Ordinal) ? path.Words.Forks[id].Part : id.TrimEnd('+');
        _endingsRow = key;
        if (part == _questChosen)
            UpdateQuests(s, fromPlayer: true);
        else
            ShowInPane(part, "tile");
    }
}
