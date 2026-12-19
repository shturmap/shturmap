using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Cli.QuestRun;
using Shturmap.Cli.Wiki;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Data.Tests;

public sealed class QuestRunCorrectionsTests
{
    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, ApiTask>> Loaded() =>
        new Dictionary<string, IReadOnlyDictionary<string, ApiTask>> { ["pve"] = QuestCorrectionsTests.Tasks() };

    private const string Line = "wiki:0123456789abcdef", OtherLine = "wiki:fedcba9876543210";

    // An entry's identity: no two entries of a draft may share it.
    private static string Identity(JsonObject e) => string.Join("|", e["kind"], e["quest"], e["objective"], e["line"], e["modes"]?.ToJsonString());

    private static QuestFact Fact(string kind, JsonNode? value, string? target = null, bool mark = false, string? line = null) => QuestRunRules.Decide(new()
    {
        Fact = QuestCorrectionsTests.Quest + "|" + kind + "|" + (target ?? line) + "|pve", Quest = QuestCorrectionsTests.Quest,
        Kind = kind, Target = target, Modes = ["pve"], MarkOnly = mark,
        Values = new()
        {
            TarkovDev = new(null, new()),
            Wiki = new(value, new() { ["rev"] = 101 }),
        },
    });

    [Fact]
    public void Draft_ships_v1_kinds_marks_and_stable_lines_but_not_open_or_loyalty()
    {
        var facts = new[]
        {
            Fact(WikiCompare.MinLevel, JsonValue.Create(7)),
            Fact(WikiCompare.UnlockedBy, new JsonArray(new JsonArray(QuestCorrectionsTests.Map, "completed"))),
            Fact(WikiCompare.Keys, new JsonArray(QuestCorrectionsTests.Previous)),
            Fact(WikiCompare.HandOverCount, JsonValue.Create(3), QuestCorrectionsTests.Objective),
            Fact(WikiCompare.HandOverFir, JsonValue.Create(true), QuestCorrectionsTests.Objective),
            Fact(WikiCompare.Maps, new JsonArray(QuestCorrectionsTests.Previous)),
            Fact(WikiCompare.HandOverItem, new JsonArray(QuestCorrectionsTests.Item), mark: true, line: Line),
            Fact(WikiCompare.Loyalty, JsonValue.Create(2), mark: true),
            Fact(WikiCompare.LoyaltyQuests, JsonValue.Create(2), mark: true),
            Fact(WikiCompare.Kappa, JsonValue.Create(true)),
            Fact(WikiCompare.Lightkeeper, JsonValue.Create(true)),
        };
        var open = Fact(WikiCompare.HandOverCount, JsonValue.Create(9));
        open.Values.History = new(true, true, ["invented evidence"]);
        QuestRunRules.Decide(open);
        var draft = QuestRunCorrections.Build(1, facts.Append(open), Loaded());
        var entries = QuestCorrections.Parse(draft.Json).Facts;
        Assert.Equal(7, entries.Count);
        Assert.Equal(7, draft.Added);
        Assert.Equal(entries.Select(e => e["kind"]!.GetValue<string>()).Order(StringComparer.Ordinal), entries.Select(e => e["kind"]!.GetValue<string>()));
        Assert.Equal(QuestCorrectionsTests.Objective, entries.Single(e => e["kind"]!.GetValue<string>() == "maps")["objective"]!.GetValue<string>());
        var mark = Assert.Single(entries, e => e["mark"]?.GetValue<bool>() == true);
        Assert.Null(mark["value"]);
        Assert.NotNull(mark["other"]);
        Assert.Contains("open, not shipped", draft.Diff);
        Assert.Contains("loyalty level: not shipped", draft.Diff);
        Assert.Contains("LL quests: not shipped", draft.Diff);
        Assert.Equal(draft.Json, QuestRunCorrections.Build(1, facts.Reverse().Prepend(open), Loaded()).Json);
        // Split lines, never assume LF: CI checks the source out as CRLF.
        Assert.Equal(7, draft.Json.Split('\n').Count(l => l.TrimStart().StartsWith("{\"quest\"", StringComparison.Ordinal)));
        Assert.Null(mark["was"]);
        Assert.All(entries.Where(e => e != mark), e => Assert.NotNull(e["was"]));
        Assert.Equal(entries.Count, entries.Select(Identity).Distinct().Count());
    }

    [Fact]
    public void An_empty_wiki_prerequisite_list_is_silence_and_not_shipped()
    {
        var draft = QuestRunCorrections.Build(1, [Fact(WikiCompare.UnlockedBy, new JsonArray())], Loaded());
        Assert.Empty(QuestCorrections.Parse(draft.Json).Facts);
        Assert.Contains("an empty wiki list is silence, not shipped", draft.Diff);
    }

    [Fact]
    public void Retirement_keeps_the_old_value_retires_agreement_and_redecides_a_third_value()
    {
        var fact = Fact(WikiCompare.MinLevel, JsonValue.Create(7));
        var first = QuestRunCorrections.Build(1, [fact], Loaded());
        var kept = QuestRunCorrections.Build(2, [fact], Loaded(), first.Json);
        Assert.Equal(0, kept.Added + kept.Changed + kept.Retired);
        Assert.Single(QuestCorrections.Parse(kept.Json).Facts);
        var tasks = QuestCorrectionsTests.Tasks();
        tasks[QuestCorrectionsTests.Quest] = tasks[QuestCorrectionsTests.Quest] with { MinPlayerLevel = 7 };
        var modes = new Dictionary<string, IReadOnlyDictionary<string, ApiTask>> { ["pve"] = tasks };
        var agreed = QuestRunCorrections.Build(2, [fact], modes, first.Json);
        Assert.Empty(QuestCorrections.Parse(agreed.Json).Facts);
        Assert.Equal(1, agreed.Retired);
        Assert.Contains("tarkov.dev now agrees", agreed.Diff);
        Assert.Equal(1, agreed.Summary.Converged);
        tasks[QuestCorrectionsTests.Quest] = tasks[QuestCorrectionsTests.Quest] with { MinPlayerLevel = 4 };
        var changed = QuestRunCorrections.Build(2, [Fact(WikiCompare.MinLevel, JsonValue.Create(9))], modes, first.Json);
        Assert.Equal(1, changed.Changed);
        Assert.Equal(9, Assert.Single(QuestCorrections.Parse(changed.Json).Facts)["value"]!.GetValue<int>());
        Assert.Contains("decided again", changed.Diff);
        Assert.Equal(4, QuestCorrections.Parse(changed.Json).Facts[0]["was"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("R1 agree", "the sources now agree")]
    [InlineData("R4 tarkov.dev", "the wiki no longer gives a value")]
    [InlineData("R5 open", "open until answered")]
    public void Current_decisions_retire_a_standing_correction_even_when_tarkov_dev_keeps_was(string rule, string reason)
    {
        var first = QuestRunCorrections.Build(1, [Fact(WikiCompare.MinLevel, JsonValue.Create(7))], Loaded());
        var current = Fact(WikiCompare.MinLevel, JsonValue.Create(1));
        // A new wiki revision: the wiki itself moved.
        current.Values.Wiki = current.Values.Wiki! with { From = new() { ["rev"] = 102 } };
        current.Rule = rule;
        var next = QuestRunCorrections.Build(2, [current], Loaded(), first.Json);
        Assert.Empty(QuestCorrections.Parse(next.Json).Facts);
        Assert.Equal(1, next.Retired);
        Assert.Contains(reason, next.Diff);
    }

    [Fact]
    public void A_reread_of_the_same_revision_retires_as_no_longer_a_dispute_not_as_convergence()
    {
        var first = QuestRunCorrections.Build(1, [Fact(WikiCompare.MinLevel, JsonValue.Create(7))], Loaded());
        // Same wiki revision (101), tarkov.dev still has was: only the reading changed.
        var current = Fact(WikiCompare.MinLevel, JsonValue.Create(1));
        current.Rule = "R1 agree";
        var next = QuestRunCorrections.Build(2, [current], Loaded(), first.Json);
        Assert.Equal(1, next.Retired);
        Assert.Equal(0, next.Summary.Converged);
        Assert.Contains("re-read: no longer a dispute", next.Diff);
        Assert.DoesNotContain("the sources now agree", next.Diff);
        Assert.DoesNotContain("tarkov.dev now agrees", next.Diff);
    }

    [Fact]
    public void Was_is_the_loaded_value_and_mode_specific_values_remain_separate()
    {
        var regular = QuestCorrectionsTests.Tasks();
        regular[QuestCorrectionsTests.Quest] = regular[QuestCorrectionsTests.Quest] with { MinPlayerLevel = 4 };
        var loaded = new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>
        {
            ["pve"] = QuestCorrectionsTests.Tasks(), ["regular"] = regular,
        };
        var fact = Fact(WikiCompare.MinLevel, JsonValue.Create(7));
        fact.Modes = ["regular", "pve"];
        var entries = QuestCorrections.Parse(QuestRunCorrections.Build(1, [fact], loaded).Json).Facts;
        Assert.Equal(2, entries.Count);
        Assert.Equal([1, 4], entries.Select(e => e["was"]!.GetValue<int>()).Order());
        Assert.All(entries, e => Assert.Single(e["modes"]!.AsArray()));
        regular[QuestCorrectionsTests.Quest] = regular[QuestCorrectionsTests.Quest] with { MinPlayerLevel = 1 };
        var merged = Assert.Single(QuestCorrections.Parse(QuestRunCorrections.Build(1, [fact], loaded).Json).Facts);
        Assert.Equal(["pve", "regular"], merged["modes"]!.AsArray().Select(m => m!.GetValue<string>()));
    }

    [Fact]
    public void History_and_owner_publish_as_shturmap_and_r1_r4_never_add_entries()
    {
        var history = Fact(WikiCompare.MinLevel, JsonValue.Create(7));
        history.Values.History = new(true, false, ["invented evidence"]);
        QuestRunRules.Decide(history);
        var entry = Assert.Single(QuestCorrections.Parse(QuestRunCorrections.Build(1, [history], Loaded()).Json).Facts);
        Assert.Equal("shturmap", entry["by"]!.GetValue<string>());
        history.Values.Owner = new(JsonValue.Create(8), false, false);
        QuestRunRules.Decide(history);
        entry = Assert.Single(QuestCorrections.Parse(QuestRunCorrections.Build(1, [history], Loaded()).Json).Facts);
        Assert.Equal("shturmap", entry["by"]!.GetValue<string>());
        history.Rule = "R1 agree";
        Assert.Empty(QuestCorrections.Parse(QuestRunCorrections.Build(1, [history], Loaded()).Json).Facts);
        history.Rule = "R4 tarkov.dev";
        Assert.Empty(QuestCorrections.Parse(QuestRunCorrections.Build(1, [history], Loaded()).Json).Facts);
    }

    [Fact]
    public void A_history_decision_for_tarkov_dev_does_not_replace_its_variant_ids()
    {
        var fact = Fact(WikiCompare.UnlockedBy, new JsonArray(new JsonArray(QuestCorrectionsTests.Map, "completed")));
        // S8 stores canonical ids for prerequisite comparisons; the loaded task retains its variant's id.
        fact.Values.TarkovDev = new(new JsonArray(new JsonArray(QuestCorrectionsTests.Item, "started")), new());
        fact.Values.History = new(false, true, ["invented evidence"]);
        QuestRunRules.Decide(fact);
        Assert.Equal("none", fact.Correction);
        Assert.Empty(QuestCorrections.Parse(QuestRunCorrections.Build(1, [fact], Loaded()).Json).Facts);
    }

    [Fact]
    public void Maps_are_marked_when_several_objectives_could_carry_them_and_alternatives_are_marked()
    {
        var tasks = QuestCorrectionsTests.Tasks();
        var task = tasks[QuestCorrectionsTests.Quest];
        tasks[task.Id] = task with { Objectives = [.. task.Objectives!, task.Objectives![0] with { Id = QuestCorrectionsTests.Previous }] };
        var loaded = new Dictionary<string, IReadOnlyDictionary<string, ApiTask>> { ["pve"] = tasks };
        var maps = Fact(WikiCompare.Maps, new JsonArray(QuestCorrectionsTests.Previous), mark: true);
        var alternatives = Fact(WikiCompare.UnlockedBy, new JsonArray(new JsonArray(QuestCorrectionsTests.Previous, "completed")), mark: true);
        var entries = QuestCorrections.Parse(QuestRunCorrections.Build(1, [maps, alternatives], loaded).Json).Facts;
        Assert.Equal(2, entries.Count);
        Assert.All(entries, e => { Assert.True(e["mark"]!.GetValue<bool>()); Assert.NotNull(e["other"]); });
    }

    [Fact]
    public void Each_wiki_only_hand_over_is_one_mark_with_its_item_count_and_found_in_raid()
    {
        QuestFact[] LineFacts(string line, string item, int count) =>
        [
            Fact(WikiCompare.HandOverItem, new JsonArray(item), mark: true, line: line),
            Fact(WikiCompare.HandOverCount, JsonValue.Create(count), mark: true, line: line),
            Fact(WikiCompare.HandOverFir, JsonValue.Create(true), mark: true, line: line),
        ];
        var draft = QuestRunCorrections.Build(1, [.. LineFacts(Line, QuestCorrectionsTests.Item, 3), .. LineFacts(OtherLine, QuestCorrectionsTests.Previous, 3)], Loaded());
        var entries = QuestCorrections.Parse(draft.Json).Facts;
        Assert.Equal(2, entries.Count);
        Assert.Equal(entries.Count, entries.Select(Identity).Distinct().Count());
        Assert.Equal([Line, OtherLine], entries.Select(e => e["line"]!.GetValue<string>()).Order(StringComparer.Ordinal));
        Assert.All(entries, e =>
        {
            Assert.Equal("handOverItem", e["kind"]!.GetValue<string>());
            Assert.Null(e["objective"]);
            Assert.Null(e["value"]);
            Assert.True(e["mark"]!.GetValue<bool>());
            Assert.Equal(3, e["other"]!["count"]!.GetValue<int>());
            Assert.True(e["other"]!["foundInRaid"]!.GetValue<bool>());
        });
        var first = entries.Single(e => e["line"]!.GetValue<string>() == Line);
        Assert.Equal(QuestCorrectionsTests.Item, Assert.Single(first["other"]!["items"]!.AsArray())!.GetValue<string>());
        // A second run with the same facts keeps both lines apart.
        var again = QuestRunCorrections.Build(2, [.. LineFacts(Line, QuestCorrectionsTests.Item, 3), .. LineFacts(OtherLine, QuestCorrectionsTests.Previous, 3)], Loaded(), draft.Json);
        Assert.Equal(0, again.Added + again.Changed + again.Retired);
    }

    [Fact]
    public void Unresolved_owner_ids_are_not_written_as_text_in_the_draft()
    {
        var fact = Fact(WikiCompare.Keys, new JsonArray(QuestCorrectionsTests.Item));
        fact.Values.Owner = new(new JsonArray("wiki:Unresolved test item"), true, false);
        QuestRunRules.Decide(fact);
        var draft = QuestRunCorrections.Build(1, [fact], Loaded());
        Assert.Empty(QuestCorrections.Parse(draft.Json).Facts);
        Assert.DoesNotContain("Unresolved test item", draft.Json);
        Assert.Contains("unresolved ids, not shipped", draft.Diff);
    }

    [Fact]
    public void Publish_refuses_an_unfinished_newest_run_and_a_stale_draft_then_copies_only_the_draft()
    {
        var root = Path.Combine(Path.GetTempPath(), "shturmap-corrections-" + Guid.NewGuid().ToString("N"));
        try
        {
            var run = Path.Combine(root, "quest-run", "runs", "1");
            Directory.CreateDirectory(run);
            var destination = Path.Combine(root, "output.json");
            Assert.Throws<InvalidOperationException>(() => QuestRunCorrections.Publish(root, destination));
            var draft = QuestRunCorrections.Build(1, [Fact(WikiCompare.MinLevel, JsonValue.Create(7))], Loaded());
            System.IO.File.WriteAllText(Path.Combine(run, "manifest.json"), JsonSerializer.Serialize(new QuestRunManifest { Run = 1, StartedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Finished = true, Corrections = draft.Summary }, QuestRunReader.Json));
            System.IO.File.WriteAllText(Path.Combine(run, "corrections.draft.json"), draft.Json);
            Assert.Equal(1, QuestRunCorrections.Publish(root, destination).Added);
            Assert.Equal(draft.Json, System.IO.File.ReadAllText(destination));
            var run2 = Path.Combine(root, "quest-run", "runs", "2");
            Directory.CreateDirectory(run2);
            Assert.Throws<InvalidOperationException>(() => QuestRunCorrections.Publish(root, destination));
            System.IO.File.WriteAllText(Path.Combine(run2, "manifest.json"), JsonSerializer.Serialize(new QuestRunManifest { Run = 2, StartedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Finished = true, Corrections = draft.Summary }, QuestRunReader.Json));
            System.IO.File.WriteAllText(Path.Combine(run2, "corrections.draft.json"), draft.Json);
            var stale = Assert.Throws<InvalidOperationException>(() => QuestRunCorrections.Publish(root, destination));
            Assert.Contains("newest run", stale.Message);
            var fresh = QuestRunCorrections.Build(2, [Fact(WikiCompare.MinLevel, JsonValue.Create(8))], Loaded());
            System.IO.File.WriteAllText(Path.Combine(run2, "corrections.draft.json"), fresh.Json);
            System.IO.File.WriteAllText(Path.Combine(run2, "manifest.json"), JsonSerializer.Serialize(
                new QuestRunManifest { Run = 2, StartedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Corrections = fresh.Summary }, QuestRunReader.Json));
            Assert.Contains("not finished", Assert.Throws<InvalidOperationException>(() => QuestRunCorrections.Publish(root, destination)).Message);
            Assert.Equal(draft.Json, System.IO.File.ReadAllText(destination));
        }
        finally { Directory.Delete(root, true); }
    }
}
