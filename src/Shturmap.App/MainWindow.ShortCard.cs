using Microsoft.UI.Xaml;
using Shturmap.App.Controls;
using Shturmap.Core.Quests;
using Shturmap.Map;
using Shturmap.Session;
using Windows.Foundation;

namespace Shturmap.App;

/// <summary>A quest's short card (docs/QUESTVIEW.md §15, <i>Pointing: the short card</i>; owner, 2026-12-22): what it shows
/// now, the same in Plan and in a raid but for the distances and what is still needed.</summary>
public sealed partial class MainWindow
{
    private ShortCardView? BuildShortCard(string quest)
    {
        if (_snapshot is not { Data: { } data } s || BuildCard(quest) is not { } card
            || Session.QuestList.Details(data, s.Sources, s.Quests, quest, s.Ticks, s.Story) is not { } details)
            return null;
        // A chapter shows the part the player is at.
        var part = ShortCards.CurrentPart(details);
        var of = part?.Link.QuestId ?? quest;
        var shown = part is null ? card : BuildCard(of) ?? card;
        var objectives = part?.Objectives ?? card.Objectives;
        var raid = ViewModel.InRaid ? RaidOf(s, data, of, objectives) : null;
        var words = ShortWords(s, data, of);
        var ordered = raid is null ? objectives.OrderBy(o => o.Done) : objectives.OrderBy(o => o.Done).ThenBy(o => raid.Order.ToList().IndexOf(o.ObjectiveId));
        var lines = ordered.Select(o =>
        {
            var readout = raid?.Readouts.GetValueOrDefault(o.ObjectiveId);
            return new ShortCardLine(o.ObjectiveId, o.Kind, words.GetValueOrDefault(o.ObjectiveId) ?? o.Text, readout?.Distance ?? "", Caps.Of(readout?.Way ?? ""),
                readout?.Instead ?? "", o.Done, o.Tickable);
        }).ToList();
        var bring = raid is null ? shown.Needs : RaidDetails.Keep(details with { Card = shown }, data, RaidMapIds(s, data));
        return new ShortCardView(quest, details.Name, card.Kind, details.Story ? null : card.TraderId,
            details.Story ? SessionTexts.QuestViewStory : data.TraderName(data.Tasks[quest].Trader), s.Picks.Contains(quest),
            _session.QuestPictureSets(data, quest).SelectMany(set => set.Pictures).DistinctBy(p => p.File, StringComparer.OrdinalIgnoreCase).Count(),
            details.Mark == QuestMark.Active ? "" : details.State, part?.FromWiki is { Length: > 0 } wiki ? wiki : card.FromWiki, lines, bring);
    }

    // Each objective in a few words, as the lists and NEXT say it: the same rules, for all of the quest's at once.
    private IReadOnlyDictionary<string, string> ShortWords(SessionSnapshot s, Shturmap.Data.TarkovDev.GameData data, string quest)
    {
        if (data.Tasks.GetValueOrDefault(quest) is not { } task)
            return new Dictionary<string, string>();
        var here = (s.Content?.Objectives ?? []).Where(o => o.Quest.Id == quest).DistinctBy(o => o.Objective.Id).ToDictionary(o => o.Objective.Id, StringComparer.Ordinal);
        var map = ViewModel.InRaid ? s.RaidMap : s.Map;
        // Words the player's own screenshots gave stand as they are.
        return Planning.ObjectiveSynopses(data,
            (task.Objectives ?? []).Where(o => s.Story.Words(data, task, o.Id) is null).Select(o => here.GetValueOrDefault(o.Id) ?? new ObjectiveOnMap(task, o, [], false)),
            map is null ? new HashSet<string>() : data.MapIdsSharing(map.NormalizedName));
    }

    // What a quest's card opens beside: a row of the lists as wide as the lists, so the card stands beside them all.
    private Rect BesideOf(FrameworkElement element, CardKey key, Rect row)
    {
        if (key is not CardKey.Quest || !IsInside(element, Rail))
            return row;
        var right = Rail.TransformToVisual(Content).TransformPoint(new Point(Rail.ActualWidth, 0)).X + 2;
        return right > row.Right ? new Rect(row.X, row.Y, right - row.X, row.Height) : row;
    }

    // The room a quest's mark takes on the map, for its card to stand clear of it.
    private static Rect MarkAt(Point at) => new(at.X - 16, at.Y - 16, 32, 32);
}
