using Shturmap.App.Rules;

namespace Shturmap.Core.Tests;

// PLAN | DESK | QUESTS and the quest view's list rules (docs/QUESTVIEW.md §2, §3).
public class QuestsSwitchTests
{
    [Fact]
    public void A_raid_shows_raid_and_the_desk_stands_over_the_quest_view()
    {
        Assert.Equal(WindowState.Raid, QuestsSwitch.Shown(inRaid: true, deskChosen: false, questsChosen: true));
        Assert.Equal(WindowState.Quests, QuestsSwitch.Shown(inRaid: false, deskChosen: false, questsChosen: true));
        Assert.Equal(WindowState.Desk, QuestsSwitch.Shown(inRaid: false, deskChosen: true, questsChosen: true));
        Assert.Equal(WindowState.Plan, QuestsSwitch.Shown(inRaid: false, deskChosen: false, questsChosen: false));
    }

    [Fact]
    public void The_arrows_step_through_the_three_words_and_stop_at_the_ends()
    {
        Assert.Equal(WindowState.Desk, QuestsSwitch.ByArrow(WindowState.Plan, 0x27));
        Assert.Equal(WindowState.Quests, QuestsSwitch.ByArrow(WindowState.Desk, 0x27));
        Assert.Equal(WindowState.Quests, QuestsSwitch.ByArrow(WindowState.Quests, 0x27));
        Assert.Equal(WindowState.Desk, QuestsSwitch.ByArrow(WindowState.Quests, 0x25));
        Assert.Equal(WindowState.Plan, QuestsSwitch.ByArrow(WindowState.Plan, 0x25));
        Assert.Null(QuestsSwitch.ByArrow(WindowState.Plan, 0x28));
        Assert.Null(QuestsSwitch.ByArrow(WindowState.Raid, 0x27));
    }

    [Fact]
    public void Esc_leaves_the_quest_view_for_plan_and_a_desk_opened_over_it_for_the_quest_view()
    {
        Assert.Equal(WindowState.Plan, QuestsSwitch.Escape(WindowState.Quests, deskOverQuests: false));
        Assert.Equal(WindowState.Quests, QuestsSwitch.Escape(WindowState.Desk, deskOverQuests: true));
        Assert.Equal(WindowState.Plan, QuestsSwitch.Escape(WindowState.Desk, deskOverQuests: false));
    }

    [Fact]
    public void Leaving_the_quest_view_with_the_focus_inside_puts_it_on_the_map_list_of_plan_or_the_desk()
    {
        Assert.True(QuestsSwitch.FocusToMapList(WindowState.Plan, focusInside: true));
        Assert.True(QuestsSwitch.FocusToMapList(WindowState.Desk, focusInside: true));
        Assert.False(QuestsSwitch.FocusToMapList(WindowState.Plan, focusInside: false));
        Assert.False(QuestsSwitch.FocusToMapList(WindowState.Desk, focusInside: false));
        Assert.False(QuestsSwitch.FocusToMapList(WindowState.Raid, focusInside: true));
        Assert.False(QuestsSwitch.FocusToMapList(WindowState.Quests, focusInside: true));
    }

    [Fact]
    public void A_layout_from_the_logs_waits_for_the_pointer_and_the_players_own_moves_at_once()
    {
        Assert.True(QuestsSwitch.Waits(fromPlayer: false, pointerOverList: true));
        Assert.False(QuestsSwitch.Waits(fromPlayer: true, pointerOverList: true));
        Assert.False(QuestsSwitch.Waits(fromPlayer: false, pointerOverList: false));
    }

    [Fact]
    public void A_focused_row_that_goes_hands_the_focus_on_down_then_up()
    {
        string[] group = ["a", "b", "c", "d"];

        Assert.Equal("d", QuestsSwitch.FocusAfter(group, "b", new HashSet<string> { "a", "d" }));
        Assert.Equal("a", QuestsSwitch.FocusAfter(group, "d", new HashSet<string> { "a" }));
        Assert.Null(QuestsSwitch.FocusAfter(group, "c", new HashSet<string>()));
    }
}
