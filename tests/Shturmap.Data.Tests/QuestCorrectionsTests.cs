using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shturmap.Core.Logs;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Data.Tests;

// All ids and values are invented.
public sealed class QuestCorrectionsTests
{
    internal const string Quest = "aaaaaaaaaaaaaaaaaaaa0001", Objective = "aaaaaaaaaaaaaaaaaaaa0002",
        Item = "aaaaaaaaaaaaaaaaaaaa0003", Map = "aaaaaaaaaaaaaaaaaaaa0004", Previous = "aaaaaaaaaaaaaaaaaaaa0005";

    internal static Dictionary<string, ApiTask> Tasks() => new()
    {
        [Quest] = new(Quest, "Test Alpha", null, null, null, 1, false, false, null, null, null, false,
            [new(Previous, ["active", "complete"])],
            [new(Objective, "giveItem", null, false, [Map], null, null, 1, null, [Item], null, null, null, false)],
            [new(Map, [Item])]),
    };

    internal static string FileOf(params JsonObject[] entries) =>
        "{\"format\":1,\"run\":1,\"facts\":[" + string.Join(",", entries.Select(e => e.ToJsonString())) + "],\"quests\":[],\"retired\":[]}";

    internal static JsonObject Entry(string kind, JsonNode? value, string? objective = null) => new()
    {
        ["quest"] = Quest, ["objective"] = objective, ["kind"] = kind, ["value"] = value,
        ["was"] = null, ["by"] = "wiki", ["wiki"] = 101,
    };

    [Fact]
    public void Applies_each_value_kind_without_mutating_the_inputs()
    {
        var tasks = Tasks();
        var result = QuestCorrections.Apply(tasks, FileOf(
            Entry("minLevel", JsonValue.Create(7)),
            Entry("unlockedBy", new JsonArray(new JsonArray(Previous, "completed"))),
            Entry("neededKeys", new JsonArray(Previous)),
            Entry("count", JsonValue.Create(3), Objective),
            Entry("foundInRaid", JsonValue.Create(true), Objective),
            Entry("maps", new JsonArray(Previous), Objective)), GameMode.Pve);
        var task = result.Tasks[Quest];
        Assert.Null(result.Problem);
        Assert.Equal(7, task.MinPlayerLevel);
        Assert.Equal("complete", Assert.Single(Assert.Single(task.TaskRequirements!).Status!));
        Assert.Equal(Previous, Assert.Single(Assert.Single(task.NeededKeys!).Keys!));
        Assert.Equal(3, Assert.Single(task.Objectives!).Count);
        Assert.True(task.Objectives![0].FoundInRaid);
        Assert.Equal(Previous, Assert.Single(task.Objectives[0].Maps!));
        Assert.All(result.Done, d => { Assert.Equal("applied", d.Status); Assert.True(d.SourcesDiffer); Assert.NotNull(d.Other); });
        Assert.Equal(1, tasks[Quest].MinPlayerLevel);
        Assert.Equal(1, tasks[Quest].Objectives![0].Count);
    }

    [Fact]
    public void Equal_sets_are_no_longer_needed_and_missing_targets_are_skipped()
    {
        var gone = Entry("count", JsonValue.Create(3), Previous);
        var missingQuest = Entry("minLevel", JsonValue.Create(3));
        missingQuest["quest"] = Previous;
        var result = QuestCorrections.Apply(Tasks(), FileOf(
            Entry("minLevel", JsonValue.Create(1)), Entry("maps", new JsonArray(Map), Objective), gone, missingQuest), GameMode.Pve);
        Assert.Equal(["no longer needed", "no longer needed", "skipped", "skipped"], result.Done.Select(d => d.Status));
        Assert.All(result.Done, d => Assert.False(d.SourcesDiffer));
    }

    [Fact]
    public void Prerequisite_states_use_the_task_models_vocabulary_and_group_alternatives()
    {
        var entry = Entry("unlockedBy", new JsonArray(new JsonArray(Previous, "started")));
        var unchanged = QuestCorrections.Apply(Tasks(), FileOf(entry), GameMode.Pve);
        Assert.Equal("no longer needed", Assert.Single(unchanged.Done).Status);
        entry["value"] = new JsonArray(new JsonArray(Item, "started"), new JsonArray(Item, "failed"));
        var applied = QuestCorrections.Apply(Tasks(), FileOf(entry), GameMode.Pve);
        var need = Assert.Single(applied.Tasks[Quest].TaskRequirements!);
        Assert.Equal(Item, need.Task);
        Assert.Equal(["active", "complete", "failed"], need.Status);
        Assert.Equal("no longer needed", Assert.Single(QuestCorrections.Apply(applied.Tasks, FileOf(entry), GameMode.Pve).Done).Status);
    }

    [Fact]
    public void Marks_leave_data_unchanged_and_modes_filter_entries()
    {
        var mark = Entry("maps", null);
        mark.Remove("value");
        mark["mark"] = true;
        mark["other"] = new JsonArray(Previous);
        var filtered = Entry("minLevel", JsonValue.Create(7));
        filtered["modes"] = new JsonArray("regular");
        var tasks = Tasks();
        var result = QuestCorrections.Apply(tasks, FileOf(mark, filtered), GameMode.Pve);
        Assert.Equal(tasks[Quest], result.Tasks[Quest]);
        var done = Assert.Single(result.Done);
        Assert.Equal("mark only", done.Status);
        Assert.True(done.SourcesDiffer);
        Assert.True(JsonNode.DeepEquals(mark["other"], done.Other));
        Assert.Equal(7, QuestCorrections.Apply(tasks, FileOf(filtered), GameMode.Pvp).Tasks[Quest].MinPlayerLevel);
        Assert.Equal(7, QuestCorrections.Apply(tasks, FileOf(filtered), GameMode.Seasonal).Tasks[Quest].MinPlayerLevel);
    }

    [Fact]
    public void A_wiki_only_hand_over_is_one_mark_carrying_item_count_and_found_in_raid()
    {
        var mark = Entry("handOverItem", null);
        mark.Remove("value");
        mark["line"] = "wiki:0123456789abcdef";
        mark["mark"] = true;
        mark["other"] = new JsonObject { ["items"] = new JsonArray(Item), ["count"] = 2, ["foundInRaid"] = true };
        var tasks = Tasks();
        var result = QuestCorrections.Apply(tasks, FileOf(mark), GameMode.Pve);
        Assert.Null(result.Problem);
        Assert.Equal(tasks[Quest], result.Tasks[Quest]);
        var done = Assert.Single(result.Done);
        Assert.Equal("mark only", done.Status);
        Assert.True(JsonNode.DeepEquals(mark["other"], done.Other));
        // A hand-over's separate count, found in raid or bare item list without an objective is not format 1.
        mark["other"] = new JsonArray(Item);
        var count = Entry("count", null);
        count.Remove("value");
        count["mark"] = true;
        count["other"] = 2;
        foreach (var bad in new[] { mark, count })
            Assert.Equal(LoadFailure.Unreadable, QuestCorrections.Apply(tasks, FileOf(bad), GameMode.Pve).Problem!.Kind);
    }

    [Fact]
    public void An_empty_prerequisite_list_is_silence_and_clears_no_needs()
    {
        var tasks = Tasks();
        var result = QuestCorrections.Apply(tasks, FileOf(Entry("unlockedBy", new JsonArray())), GameMode.Pve);
        Assert.Equal(Previous, Assert.Single(result.Tasks[Quest].TaskRequirements!).Task);
        Assert.Equal("skipped", Assert.Single(result.Done).Status);
    }

    [Fact]
    public void Filling_a_silent_value_does_not_mark_a_dispute()
    {
        var tasks = Tasks();
        tasks[Quest] = tasks[Quest] with { MinPlayerLevel = null };
        var done = Assert.Single(QuestCorrections.Apply(tasks, FileOf(Entry("minLevel", JsonValue.Create(7))), GameMode.Pve).Done);
        Assert.Equal("applied", done.Status);
        Assert.False(done.SourcesDiffer);
    }

    [Fact]
    public void An_invalid_entry_prevents_the_whole_file_from_applying()
    {
        var tasks = Tasks();
        var result = QuestCorrections.Apply(tasks, FileOf(Entry("minLevel", JsonValue.Create(7)),
            Entry("count", JsonValue.Create(3))), GameMode.Pve);
        Assert.Same(tasks, result.Tasks);
        Assert.Empty(result.Done);
        Assert.Equal(LoadFailure.Unreadable, result.Problem!.Kind);
    }

    [Theory]
    [InlineData("{\"format\":2,\"run\":1,\"facts\":[],\"quests\":[],\"retired\":[]}")]
    [InlineData("{")]
    [InlineData("{\"format\":1,\"run\":1,\"facts\":[{\"quest\":\"aaaaaaaaaaaaaaaaaaaa0001\",\"kind\":\"minLevel\",\"value\":7,\"by\":\"wiki\",\"objective\":1}],\"quests\":[],\"retired\":[]}")]
    [InlineData("{\"format\":1,\"run\":1,\"facts\":[{\"kind\":\"count\"}],\"quests\":[],\"retired\":[]}")]
    public void Unreadable_files_apply_nothing_and_report_a_load_problem(string json)
    {
        var tasks = Tasks();
        var result = QuestCorrections.Apply(tasks, json, GameMode.Pve);
        Assert.Same(tasks, result.Tasks);
        Assert.Empty(result.Done);
        Assert.Equal(LoadFailure.Unreadable, result.Problem!.Kind);
    }

    // An objective done at a place that comes into the file without a map fails here until a source gives the map or a
    // review read the wiki for it (quest-run story-review; docs/UPDATES.md, step 1).
    [Fact]
    public void Every_published_story_objective_done_at_a_place_has_a_map_or_a_reviewed_reason()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !System.IO.File.Exists(Path.Combine(root.FullName, "Shturmap.slnx")))
            root = root.Parent;
        Assert.NotNull(root);
        var path = Path.Combine(root.FullName, "data", "quest-corrections.json");
        if (!System.IO.File.Exists(path))
            Assert.Skip("No published quest corrections yet.");
        var file = QuestCorrections.Parse(System.IO.File.ReadAllText(path));
        var quests = file.Quests.Concat(file.WikiParts).ToList();
        Assert.Empty(Shturmap.Cli.QuestRun.QuestRunStoryReview.Open(quests).Select(o => $"{o.Name}: {o.Type} {o.Objective}"));
        foreach (var o in quests.SelectMany(q => q["objectives"]!.AsArray()).Select(o => o!.AsObject()).Where(o => o["review"] is not null))
        {
            var reason = o["review"]!["reason"]?.GetValue<string>();
            // A hand-over's or a condition's done nowhere on a map only takes away a map its line spoke of, or names the page.
            if (o["type"]!.GetValue<string>() != "giveItem" && o["kind"]?.GetValue<string>() is null or "CompletableItem")
                Assert.Equal(reason is null, o["maps"] is JsonArray { Count: > 0 });
            if (reason is not null)
                Assert.Contains(reason, Shturmap.Cli.QuestRun.QuestRunStoryReview.Reasons);
        }
    }

    // A picture shows its objective's own place: none stands both with a chapter's start and with an objective of the
    // same part, no objective has one twice, and what is done on one map has none said to be of another.
    [Fact]
    public void Every_published_picture_shows_a_place_of_its_objective_or_where_its_chapter_starts()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !System.IO.File.Exists(Path.Combine(root.FullName, "Shturmap.slnx")))
            root = root.Parent;
        Assert.NotNull(root);
        var path = Path.Combine(root.FullName, "data", "quest-corrections.json");
        if (!System.IO.File.Exists(path))
            Assert.Skip("No published quest corrections yet.");
        var file = QuestCorrections.Parse(System.IO.File.ReadAllText(path));
        var quests = file.Quests.Concat(file.WikiParts).ToDictionary(q => q["id"]!.GetValue<string>(), StringComparer.Ordinal);
        var starts = file.Pictures.Where(p => p.Objective == Shturmap.Data.Wiki.QuestWiki.Start).ToList();
        Assert.NotEmpty(starts);
        Assert.All(starts, p => Assert.True(quests[p.Quest]["chapter"] is not null && p.Map is not null, $"{p.Quest}: {p.File}"));
        foreach (var quest in file.Pictures.GroupBy(p => p.Quest))
        {
            Assert.Empty(quest.GroupBy(p => (p.Objective, p.File)).Where(g => g.Count() > 1).Select(g => $"{quest.Key}: {g.Key}"));
            var start = quest.Where(p => p.Objective == Shturmap.Data.Wiki.QuestWiki.Start).Select(p => p.File).ToHashSet(StringComparer.Ordinal);
            Assert.Empty(quest.Where(p => p.Objective != Shturmap.Data.Wiki.QuestWiki.Start && start.Contains(p.File)).Select(p => $"{quest.Key}: {p.File}"));
            var objectives = (quests.GetValueOrDefault(quest.Key)?["objectives"] as JsonArray ?? []).ToDictionary(o => o!["id"]!.GetValue<string>(), o => o!.AsObject(), StringComparer.Ordinal);
            foreach (var picture in quest)
                if (objectives.GetValueOrDefault(picture.Objective)?["maps"] is JsonArray { Count: 1 } only && picture.Map is { } map)
                    Assert.True(only[0]!.GetValue<string>() == map, $"{quest.Key} {picture.Objective}: {picture.File} is said to be of another map");
        }
    }

    // Every mode there is, so a new one can't break the file for its players: Seasonal has nothing of its own in it and
    // takes PvP's.
    [Theory]
    [MemberData(nameof(Modes))]
    public void The_published_file_applies_in_every_mode(GameMode mode)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !System.IO.File.Exists(Path.Combine(root.FullName, "Shturmap.slnx")))
            root = root.Parent;
        Assert.NotNull(root);
        var file = System.IO.File.ReadAllText(Path.Combine(root.FullName, "data", "quest-corrections.json"));
        var result = QuestCorrections.Apply(new Dictionary<string, ApiTask>(), file, mode);
        Assert.Null(result.Problem);
        Assert.All(result.StoryEndings, e => Assert.NotNull(e.Words));
        var like = QuestCorrections.Apply(new Dictionary<string, ApiTask>(), file, mode == GameMode.Pve ? GameMode.Pve : GameMode.Pvp);
        Assert.Equal(like.Tasks.Keys, result.Tasks.Keys);
        Assert.Equal(like.StoryEndings.SelectMany(e => e.Words!.Endings.Values).Select(e => e.Rewards.Money), result.StoryEndings.SelectMany(e => e.Words!.Endings.Values).Select(e => e.Rewards.Money));
    }

    public static TheoryData<GameMode> Modes => [.. Enum.GetValues<GameMode>()];

    [Fact]
    public void Published_file_contains_only_short_facts()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !System.IO.File.Exists(Path.Combine(root.FullName, "Shturmap.slnx")))
            root = root.Parent;
        Assert.NotNull(root);
        var path = Path.Combine(root.FullName, "data", "quest-corrections.json");
        if (!System.IO.File.Exists(path))
            Assert.Skip("No published quest corrections yet.");
        var file = QuestCorrections.Parse(System.IO.File.ReadAllText(path));
        foreach (var fact in file.Facts)
        {
            Assert.Matches("^[0-9a-f]{24}$", fact["quest"]!.GetValue<string>());
            if (fact["objective"] is { } objective)
                Assert.Matches("^[0-9a-f]{24}$", objective.GetValue<string>());
            if (fact["line"] is { } line)
                Assert.Matches("^wiki:[0-9a-f]{16}(#[0-9]+)?$", line.GetValue<string>());
            foreach (var field in new[] { "value", "other", "was" })
                if ((fact[field] is JsonObject handOver ? handOver["items"] : fact[field]) is JsonArray values)
                    foreach (var value in values)
                    {
                        if (fact["kind"]!.GetValue<string>() == "keys")
                            Assert.All(value!.AsArray(), k => Assert.Matches("^[0-9a-f]{24}$", k!.GetValue<string>()));
                        else
                            Assert.Matches("^[0-9a-f]{24}$", fact["kind"]!.GetValue<string>() == "unlockedBy"
                                ? value![0]!.GetValue<string>() : value!.GetValue<string>());
                    }
            Check(fact);
        }
        // Added quests (story chapters and steps): game ids, short classes, zone ids and a short proper name. The game's
        // own names and zone ids may hold quotes and a point inside a word ("5.Didn't_Escape_lighthouse"), never a
        // sentence's end.
        foreach (var quest in file.Quests)
        {
            Assert.Matches("^[0-9a-f]{24}$", quest["id"]!.GetValue<string>());
            Short(quest);
        }
        // The parts only the wiki tells of: ids of ours, the wiki's licence and their raid brief's lines.
        foreach (var part in file.WikiParts)
        {
            Assert.Matches("^wiki:[a-z0-9:-]+$", part["id"]!.GetValue<string>());
            Assert.Equal("CC BY-NC-SA", part["wiki"]!["licence"]!.GetValue<string>());
            var brief = Shturmap.Data.Wiki.QuestWiki.ReadBriefs(part["brief"] is { } b ? new JsonArray(b.DeepClone()) : null);
            Assert.Equal(part["brief"] is null ? 0 : 1, brief.Count);
            Assert.All(brief, x => Assert.True(x.Quest == part["id"]!.GetValue<string>() && x.Lines.Count is >= Shturmap.Cli.QuestRun.QuestRunBriefs.MinLines and <= Shturmap.Cli.QuestRun.QuestRunBriefs.MostLines && x.Lines.All(l => l.Text.Length <= 160)));
            var facts = part.DeepClone().AsObject();
            facts.Remove("brief");
            Short(facts);
        }
        // The endings: ids, names and short notes, with a way for every part of the chapter.
        foreach (var endings in file.StoryEndings)
        {
            Assert.Null(Shturmap.Cli.QuestRun.QuestRunStoryEndings.Problem(endings, [.. file.Quests, .. file.WikiParts]));
            var facts = endings.DeepClone().AsObject();
            facts.Remove("words");
            Short(facts);
            // What they say (docs/QUESTVIEW.md §21): Shturmap's own short texts, in the app's plain punctuation.
            Assert.Equal("CC BY-NC-SA", endings["words"]!["licence"]!.GetValue<string>());
            Told(endings["words"]);
        }
        static void Told(JsonNode? node)
        {
            if (node is JsonObject obj)
                foreach (var (_, value) in obj) Told(value);
            else if (node is JsonArray array)
                foreach (var value in array) Told(value);
            else if (node is JsonValue v && v.TryGetValue<string>(out var text))
                Assert.Matches("^[A-Za-z0-9 .,:;?!()'\"/_-]{1,260}$", text);
        }
        static void Short(JsonNode? node)
        {
            if (node is JsonObject obj)
                foreach (var (key, value) in obj)
                {
                    // A wiki fragment identifies the source section; it can repeat its heading's words.
                    if (key == "wiki" && value is JsonObject wiki)
                    {
                        if (wiki["anchor"]?.GetValue<string>() is { } anchor)
                            Assert.DoesNotContain('\n', anchor);
                    }
                    else
                        Short(value);
                }
            else if (node is JsonArray array)
                foreach (var value in array) Short(value);
            else if (node is JsonValue v && v.TryGetValue<string>(out var text))
            {
                Assert.True(text.Length <= 60);
                Assert.DoesNotMatch(@"[.!?](?:\s|$)|[\r\n]|\d{4}-\d{2}-\d{2}", text);
                Assert.Matches(@"^[0-9a-f]{24}$|^[A-Za-z0-9_' :\-"".]*$", text);
            }
        }
        static void Check(JsonNode? node)
        {
            if (node is JsonObject obj)
                foreach (var (_, value) in obj) Check(value);
            else if (node is JsonArray array)
                foreach (var value in array) Check(value);
            else if (node is JsonValue v && v.TryGetValue<string>(out var text))
            {
                Assert.True(text.Length <= 60);
                Assert.DoesNotMatch(@"[.!?](?:\s|$)|[\r\n]|\d{4}-\d{2}-\d{2}", text);
                // V1 has ids and short classes, including source prerequisite states in "was".
                Assert.True(Regex.IsMatch(text, "^[0-9a-f]{24}$|^[A-Za-z/]*$|^wiki:[0-9a-f]{16}(#[0-9]+)?$"));
            }
        }
    }
}
