using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Shturmap.App.Controls;
using Shturmap.Data.Wiki;
using Shturmap.Session;

namespace Shturmap.App;

// A quest's pictures in the middle (owner, 2026-12-19; docs/QUESTVIEW.md §16): a click or Enter on any picture thumbnail
// (the pane, a preview card, the widened details, the raid's landmarks) shows all of the quest's pictures at once over
// Plan's map, Quests' middle or, in a raid, the map's room right of the rail; the pane and the rail stay. Out of a raid a
// thumbnail outside the pane shows its quest there first. They close with their back button or Esc, and by themselves when the
// view, the quest shown or the raid's quest changes, a raid loads or ends, or screenshot taps ask for the map.
public sealed partial class MainWindow
{
    private PicturesOpen? _pictures;

    // The picture and thumbnail they opened from, for the focus to come back to.
    private (QuestPicture Picture, Button? Thumb) _picturesFrom;

    // The raid rail's quest as last shown (none while the details are closed).
    private string? _raidShown;

    private void InstallPictures()
    {
        QuestCard.PicturesAsked += (quest, picture, thumb) => AskPictures(quest, picture, thumb, "card");
        QuestCard.Asked += (question, quest) =>
        {
            Ask(question == QuestQuestion.Opens ? QuestAsk.Opens(quest) : QuestAsk.Needs(quest), "card");
            if (!_questsChosen)
                SetQuests(true, "card");
        };
        RaidPane.PicturesAsked += (quest, picture, thumb) => AskPictures(quest, picture, thumb, "raid");
        PlanPictures.BackClicked += () => ClosePictures("back");
        QuestPictures.BackClicked += () => ClosePictures("back");
    }

    /// <summary>The board the pictures stand on now: Quests' middle's, or the map's (Plan, a raid).</summary>
    private PictureBoard PicturesBoard(PicturesPlace place) => place == PicturesPlace.Quests ? QuestPictures : PlanPictures;

    private PicturesPlace? PicturesPlaceNow =>
        ViewModel.InRaid ? PicturesPlace.Raid : _deskChosen ? null : _questsChosen ? PicturesPlace.Quests : PicturesPlace.Plan;

    private string? PicturesUnder => ViewModel.InRaid ? _raidShown : _questChosen;

    /// <summary>A thumbnail clicked (§16, *Opening*): out of a raid a thumbnail outside the pane shows its quest there first; the
    /// pictures open at that picture, the focus on the back button.</summary>
    private void AskPictures(string quest, QuestPicture picture, Button? thumb, string from)
    {
        if (_snapshot is not { Data: { } data } s || !data.Tasks.ContainsKey(quest))
            return;
        if (!ViewModel.InRaid)
        {
            if (_deskChosen)
                SetDesk(false, "pictures");
            if (from != "pane" && _questChosen != quest)
                ShowInPane(quest, "picture");
        }
        _cards.CloseAll();
        if (PicturesPlaceNow is not { } place)
            return;
        var was = _pictures;
        if (was is not null)
            PicturesBoard(was.Place).Visibility = Visibility.Collapsed;
        _pictures = new PicturesOpen(quest, place, PicturesUnder);
        _picturesFrom = (picture, thumb);
        Study.Ui("pictures.open", ("quest", quest), ("file", picture.File), ("from", from));
        AppLog.Info($"Quest pictures: {quest} open over the {place} ({from})");
        ShowPictures(s, picture);
        var board = PicturesBoard(place);
        if (place == PicturesPlace.Quests)
            UpdateQuests(s, fromPlayer: true);
        if (QuestsMotion && was is null)
        {
            board.Opacity = 0;
            QuestMotion.Run(board, null, null, 1, 180, QuestMotion.Out);
        }
        else
            board.Opacity = 1;
        void Focus(object sender, RoutedEventArgs e)
        {
            board.BackButton.Loaded -= Focus;
            board.BackButton.Focus(FocusState.Programmatic);
        }
        if (board.BackButton.IsLoaded)
            board.BackButton.Focus(FocusState.Programmatic);
        else
            board.BackButton.Loaded += Focus;
    }

    /// <summary>The open quest's pictures (again: a picture loaded or failed, the connection went), one large at
    /// <paramref name="start"/> where given.</summary>
    private PictureBoardFrames ShowPictures(SessionSnapshot s, QuestPicture? start = null)
    {
        if (_pictures is not { } open || s.Data is not { } data)
            return PictureBoardFrames.None;
        var quest = open.Quest;
        var card = BuildCard(quest);
        var objectives = card?.Objectives.ToDictionary(o => o.ObjectiveId, StringComparer.Ordinal) ?? [];
        var order = data.Tasks.GetValueOrDefault(quest)?.Objectives?.Select(o => o.Id).ToList() ?? [];
        var sets = _session.QuestPictureSets(data, quest);
        var shelf = _session.QuestPictureShelfOf(sets, inRaid: open.Place == PicturesPlace.Raid);
        var frames = QuestPictureShelf.Board(shelf, order);
        // The line under a caption: its objective's maps, as the objective's row says them.
        string Maps(PictureFrame frame) => objectives.GetValueOrDefault(frame.Picture.Objective)?.Where ?? "";
        // Opened, they start in all pictures, one large's start the thumbnail clicked.
        var k = start is null ? (int?)null : frames.Frames.FirstOrDefault(f => f.Picture.File == start.File)?.Number ?? 1;
        var board = PicturesBoard(open.Place);
        board.Show(quest, Session.QuestList.NameOf(data, quest, s.Story), frames, Maps, PicturesBack(open.Place, data), QuestsMotion,
            sets.SelectMany(set => set.Pictures).DistinctBy(p => p.File, StringComparer.OrdinalIgnoreCase).Count(), k);
        board.Visibility = Visibility.Visible;
        HideUnderPictures(open.Place != PicturesPlace.Quests);
        return frames;
    }

    // The back button's words: what the pictures cover (§16, *Head*).
    private string PicturesBack(PicturesPlace place, Shturmap.Data.TarkovDev.GameData data)
    {
        if (place != PicturesPlace.Quests)
            return ViewTexts.PicturesBackMap;
        return QuestMiddleUnder(data) switch
        {
            Session.QuestMiddle.Graph => ViewTexts.PicturesBackGraph,
            Session.QuestMiddle.Web => ViewTexts.PicturesBackWeb,
            Session.QuestMiddle.Map => ViewTexts.PicturesBackMap,
            _ => ViewTexts.PicturesBackDetails,
        };
    }

    /// <summary>
    /// Closes the pictures at once: the middle comes back as it was, the focus on the thumbnail they came from where it still
    /// stands, else on the pane's or the rail's scroller (§16, *Closing*). False where none were open.
    /// </summary>
    /// <param name="focus">Take the focus back: always for the back button and Esc; for a closing by itself only where the
    /// focus was in the pictures.</param>
    private bool ClosePictures(string how, bool? focus = null)
    {
        if (_pictures is not { } open)
            return false;
        var board = PicturesBoard(open.Place);
        var focusInside = FocusManager.GetFocusedElement(Content.XamlRoot) is DependencyObject focused && IsInside(focused, board);
        _pictures = null;
        board.Visibility = Visibility.Collapsed;
        HideUnderPictures(false);
        Study.Ui("pictures.close", ("quest", open.Quest), ("how", how));
        AppLog.Info($"Quest pictures: {open.Quest} closed ({how})");
        if (open.Place == PicturesPlace.Quests && _questsChosen && _snapshot is { } s)
            UpdateQuests(s, fromPlayer: true);
        if (focus ?? focusInside)
        {
            var (picture, thumb) = _picturesFrom;
            var again = open.Place == PicturesPlace.Raid ? RaidPane.ThumbOf(picture) : _questDetails?.ThumbOf(picture);
            Control? target = again ?? (thumb is { IsLoaded: true } ? thumb : null);
            target ??= open.Place == PicturesPlace.Raid ? RaidPane.Scroll : _questDetails?.Scroll;
            if (target is not null)
            {
                target.Focus(FocusState.Programmatic);
                target.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
            }
        }
        _picturesFrom = default;
        return true;
    }

    // The map's buttons, foot and Quest details stand under the pictures out of sight, and out of the screen reader's and
    // the layout check's reach: transparent while the pictures cover them (they take no part in any motion).
    private void HideUnderPictures(bool hidden)
    {
        foreach (var part in new UIElement[] { MapControls, MapFoot, QuestDetailsButton })
        {
            part.Opacity = hidden ? 0 : 1;
            part.IsHitTestVisible = !hidden;
        }
    }

    /// <summary>The pictures close by themselves where the view or the quest they opened under changed (§16, *Closing*).</summary>
    private void CheckPictures(string how)
    {
        if (_pictures is { } open && !QuestShown.PicturesStay(open, PicturesPlaceNow, PicturesUnder))
            ClosePictures(how, focus: null);
    }

    /// <summary>A wiki picture loaded or failed: the open pictures again, where they stand.</summary>
    private void RefreshPictures()
    {
        if (_pictures is not null && _snapshot is { } s)
            ShowPictures(s);
    }
}
