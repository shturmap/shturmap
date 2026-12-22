using System.Text.Json.Nodes;
using Shturmap.Cli.QuestRun;
using Shturmap.Cli.Wiki;
using Shturmap.Core.Logs;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Data.Tests;

/// <summary>Which key an objective needs, by a made-up quest page (docs/QUESTVIEW.md §20).</summary>
public class QuestRunKeysTests
{
    private const string Quest = "aaaaaaaaaaaaaaaaaaaa0001", Visit = "aaaaaaaaaaaaaaaaaaaa0002", Stash = "aaaaaaaaaaaaaaaaaaaa0003", Shoot = "aaaaaaaaaaaaaaaaaaaa0004",
        Mill = "aaaaaaaaaaaaaaaaaaaa0011", Cabin = "aaaaaaaaaaaaaaaaaaaa0012", Attic = "aaaaaaaaaaaaaaaaaaaa0013", Other = "aaaaaaaaaaaaaaaaaaaa0014";

    private static readonly Dictionary<string, string> Items = new(StringComparer.Ordinal)
    {
        [Mill] = "Old Mill room 3 key", [Cabin] = "Harbour cabin key", [Attic] = "Attic key", [Other] = "Pump house key",
    };

    private const string Page = """
        == Objectives ==
        * Obtain the lighter in the [[Harbour cabin key|harbour cabin]]
        * Stash the lighter in Old Mill room 3
        * Eliminate 3 targets
        == Guide ==
        The cabin is by the water. An [[Attic key]] is required to look at it from above. No [[Attic key]] is needed below.
        """;

    private static WikiQuest PageQuest(string page = Page) => new(Quest, "Test errand", "Test Trader", 701, 801, "Test errand", page,
        [Objective(Visit, "findQuestItem", "Obtain the lighter in the harbour cabin"), Objective(Stash, "plantItem", "Stash the lighter in Old Mill room 3"),
            Objective(Shoot, "shoot", "Eliminate 3 targets")]);

    private static JsonObject Objective(string id, string type, string text) => new() { ["id"] = id, ["type"] = type, ["text"] = text, ["maps"] = new JsonArray() };

    private static List<List<string>>? Keys(string objective, List<List<string>> current, IReadOnlyList<string>? wanted = null, QuestRunWikiRead? read = null, string page = Page) =>
        QuestRunKeys.For(PageQuest(page), objective, current, wanted ?? [], Items, QuestRunKeys.Ids(Items), read ?? QuestRunWikiRead.None);

    [Fact]
    public void A_key_on_the_wrong_objective_goes_and_the_one_its_own_line_links_comes()
    {
        // The page names the pump house nowhere; the objective's line links the cabin's key.
        Assert.Equal([[Cabin]], Keys(Visit, [[Other]])!);
        Assert.Null(Keys(Visit, [[Cabin]]));
        // Either of two keys: one the page names keeps the set.
        Assert.Equal([[Mill]], Keys(Stash, [[Mill], [Other]])!);
        Assert.Null(Keys(Stash, [[Mill, Other]]));
        // A place's own name names its key, though the page has no link to it.
        Assert.Null(Keys(Stash, [[Mill]]));
        // What the objective finds or stashes is not its way in, and a kill needs no key of its line.
        Assert.Null(Keys(Visit, [], [Cabin]));
        Assert.Null(Keys(Shoot, []));
    }

    [Fact]
    public void A_reviewed_key_stands_until_the_guide_changes()
    {
        var pages = new Dictionary<long, (long, List<WikiSection>)> { [701] = (801, WikiSections.Parse(Page)) };
        var empty = QuestRunCorrections.Build(1, [], new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>()).Json;
        var read = QuestRunWikiRead.Of(QuestRunWikiRead.Apply(empty, [$$"""{"page":701,"objective":"{{Stash}}","keys":[["{{Mill}}","{{Attic}}"]]}"""], pages).Json);
        Assert.Equal([[Mill, Attic]], Keys(Stash, [[Mill]], read: read)!);
        Assert.Null(Keys(Stash, [[Mill, Attic]], read: read));
        Assert.Null(Keys(Stash, [[Mill]], read: read, page: Page.Replace("by the water", "on the hill")));
    }

    [Fact]
    public void A_section_needs_the_keys_its_table_and_its_words_require()
    {
        const string page = """
            == Guide ==
            {| class="wikitable"
            ! colspan="4" | Related Quest Items
            |-
            ! Icon
            ! Item name
            ! Amount
            ! Requirement
            |-
            | [[File:Mill key icon.png]]
            | [[Old Mill room 3 key]]
            | 1
            | Required
            |-
            | [[File:Pump key icon.png]]
            | [[Pump house key]]
            | 1
            | Optional
            |}
            The attic needs an [[Attic key]] to enter. No [[Harbour cabin key]] is required. Room [[Pump house key|G22]] is locked.
            """;
        Assert.Equal(["Old Mill room 3 key", "Attic key"], QuestRunKeys.Needed(Assert.Single(WikiSections.Parse(page), s => s.Heading == "Guide")));
        Assert.False(QuestRunKeys.IsKey("Key tool"));
        Assert.False(QuestRunKeys.IsKey("RFID keycard encryption device"));
    }

    [Fact]
    public void An_objectives_keys_are_corrected_in_the_apps_data()
    {
        var task = System.Text.Json.JsonSerializer.Deserialize(
            $$"""{"id":"{{Quest}}","name":"q","trader":"bbbbbbbbbbbbbbbbbbbbbbbb","taskRequirements":[],"neededKeys":[],"objectives":[{"id":"{{Stash}}","type":"plantItem","description":"d","maps":[],"requiredKeys":[["{{Other}}"]]}]}""",
            ApiJsonContext.Default.ApiTask)!;
        var tasks = new Dictionary<string, ApiTask> { [Quest] = task };
        string File(string more) => $$"""{"format":1,"run":1,"facts":[],"objectiveKeys":[{"quest":"{{Quest}}","kind":"keys","value":[["{{Mill}}"]],"was":[["{{Other}}"]],"by":"wiki"{{more}}}],"quests":[],"retired":[]}""";
        var result = QuestCorrections.Apply(tasks, File($$""","objective":"{{Stash}}" """), GameMode.Pve);
        Assert.Null(result.Problem);
        Assert.Equal([[Mill]], Assert.Single(result.Tasks[Quest].Objectives!).RequiredKeys!);
        Assert.Equal("applied", Assert.Single(result.Done).Status);
        // A quest has its keys under another kind: without an objective this is not format 1.
        Assert.NotNull(QuestCorrections.Apply(tasks, File(""), GameMode.Pve).Problem);
        // Among the facts 0.9.0-beta.1 would refuse the whole file for it, so this build does as well.
        Assert.NotNull(QuestCorrections.Apply(tasks, File($$""","objective":"{{Stash}}" """).Replace("\"facts\":[],\"objectiveKeys\"", "\"facts\"", StringComparison.Ordinal), GameMode.Pve).Problem);
    }
}
