using System.Text.Json.Nodes;
using Shturmap.Core.Logs;
using Shturmap.Data.TarkovDev;
using Shturmap.Data.Wiki;

namespace Shturmap.Data.Tests;

// The raid briefs and picture records of the corrections file (docs/QUESTVIEW.md §9, §10). Every id, title, line,
// author and licence is invented.
public sealed class QuestWikiTests
{
    private const string Quest = QuestCorrectionsTests.Quest, Objective = QuestCorrectionsTests.Objective;

    internal static JsonObject Brief(string language = "en", string quest = Quest) => new()
    {
        ["quest"] = quest, ["lang"] = language, ["page"] = 101, ["rev"] = 202, ["title"] = "Test Alpha", ["licence"] = "Test licence 1.0",
        ["lines"] = new JsonArray(
            new JsonObject { ["text"] = "Made-up line one.", ["section"] = "Made-up guide", ["anchor"] = "Made-up guide" },
            new JsonObject { ["text"] = "Made-up line two.", ["section"] = "Made-up notes", ["anchor"] = "Made-up_notes" }),
    };

    internal static JsonObject Picture(string file, string? place = "zone_a", string? caption = null) => new()
    {
        ["quest"] = Quest, ["objective"] = Objective, ["place"] = place, ["page"] = "Test Alpha", ["file"] = file,
        ["filePage"] = "https://escapefromtarkov.fandom.com/wiki/" + file.Replace(' ', '_'), ["uploader"] = "Made-up uploader",
        ["licence"] = "Test licence 2.0", ["caption"] = caption,
    };

    private static GameData Data(QuestCorrections.Result? corrections) => new()
    {
        Mode = GameMode.Pve, Language = "en", Maps = new Dictionary<string, ApiMap>(), Tasks = corrections?.Tasks ?? new Dictionary<string, ApiTask>(),
        Traders = new Dictionary<string, ApiTrader>(), MapDefinitions = [], CheckedAt = DateTimeOffset.UnixEpoch, QuestCorrections = corrections,
    };

    internal static string FileWith(JsonArray briefs, JsonArray pictures, params JsonObject[] facts) =>
        new JsonObject
        {
            ["format"] = 1, ["run"] = 3, ["facts"] = new JsonArray([.. facts]), ["quests"] = new JsonArray(), ["retired"] = new JsonArray(),
            ["briefs"] = briefs, ["pictures"] = pictures,
        }.ToJsonString();

    [Fact]
    public void Briefs_keep_their_sources_and_link_each_line_to_its_section()
    {
        var file = QuestCorrections.Parse(FileWith(new JsonArray(Brief()), new JsonArray()));
        var brief = Assert.Single(file.Briefs);
        Assert.Equal((Quest, "en", 101L, 202L, "Test licence 1.0"), (brief.Quest, brief.Language, brief.Page, brief.Revision, brief.Licence));
        Assert.Equal(["Made-up guide", "Made-up notes"], brief.Lines.Select(l => l.Section));
        Assert.Equal("https://escapefromtarkov.fandom.com/wiki/Test_Alpha", brief.PageUrl.AbsoluteUri);
        Assert.Equal("https://escapefromtarkov.fandom.com/wiki/Test_Alpha#Made-up_guide", brief.SourceOf(brief.Lines[0]).AbsoluteUri);
    }

    [Fact]
    public void A_brief_line_without_its_source_is_left_out_and_a_brief_without_lines_or_credit_too()
    {
        var partial = Brief();
        partial["lines"]!.AsArray().Add(new JsonObject { ["text"] = "No section.", ["anchor"] = "x" });
        partial["lines"]!.AsArray().Add(new JsonObject { ["text"] = "Bad anchor.", ["section"] = "S", ["anchor"] = "a#b" });
        var noLicence = Brief("fr");
        noLicence.Remove("licence");
        var noRevision = Brief("es");
        noRevision["rev"] = "202";
        var noLines = Brief("it");
        noLines["lines"] = new JsonArray(new JsonObject { ["text"] = " ", ["section"] = "S", ["anchor"] = "S" });
        var briefs = QuestCorrections.Parse(FileWith(new JsonArray(partial, noLicence, noRevision, noLines), new JsonArray())).Briefs;
        Assert.Equal(2, Assert.Single(briefs).Lines.Count);
    }

    [Fact]
    public void A_brief_in_the_language_wins_and_english_stands_in_otherwise()
    {
        var german = Brief("de");
        german["lines"]![0]!["text"] = "Erfundene Zeile.";
        var result = QuestCorrections.Apply(QuestCorrectionsTests.Tasks(), FileWith(new JsonArray(Brief(), german), new JsonArray()), GameMode.Pve);
        var data = Data(result);
        Assert.Equal("de", data.RaidBrief(Quest, "de")!.Language);
        Assert.Equal("en", data.RaidBrief(Quest, "fr")!.Language);
        Assert.Null(data.RaidBrief("aaaaaaaaaaaaaaaaaaaa0009", "en"));
        Assert.Null(Data(null).RaidBrief(Quest, "en"));
    }

    [Theory]
    [InlineData("PopulationCensusThirdOfficeRightLampDesk.png", "Population Census Third Office Right Lamp Desk")]
    [InlineData("ITARNotSoLonelyBathroomMap.png", "ITAR Not So Lonely Bathroom Map")]
    [InlineData("Populationcensus3spawn.png", "Populationcensus 3spawn")]
    [InlineData("Mill_outside_Map.JPG", "Mill outside Map")]
    [InlineData("TerraGroup security post Building.png", "TerraGroup security post Building")]
    [InlineData("UrbanMedicineSpawn05 02.png", "Urban Medicine Spawn 05 02")]
    [InlineData("Ambulances Again 8.1.png", "Ambulances Again 8.1")]
    [InlineData("MP5SD.webp", "MP5SD")]
    public void A_files_name_reads_as_words(string file, string words) => Assert.Equal(words, QuestPicture.Words(file));

    [Fact]
    public void Pictures_form_a_set_per_objective_and_place_in_the_given_order()
    {
        var pictures = new JsonArray(Picture("File:Made up b.png"), Picture("File:Made up a.png", caption: "A made-up caption"),
            Picture("File:Made up c.png", place: "zone_b"), Picture("File:Made up d.png", place: null));
        var result = QuestCorrections.Apply(QuestCorrectionsTests.Tasks(), FileWith(new JsonArray(), pictures), GameMode.Pve);
        var sets = Data(result).PictureSets(Quest);
        Assert.Equal([("zone_a", 2), ("zone_b", 1), (null, 1)], sets.Select(s => (s.Place, s.Pictures.Count)));
        Assert.Equal(["Made up b", "A made-up caption"], sets[0].Pictures.Select(p => p.Shown));
        Assert.Equal("https://escapefromtarkov.fandom.com/wiki/File:Made_up_b.png", sets[0].Pictures[0].FilePage.AbsoluteUri);
        Assert.Empty(Data(result).PictureSets("aaaaaaaaaaaaaaaaaaaa0009"));
    }

    // The pictures of where a chapter starts are no objective's: in a section an older app reads past, shown on the
    // chapter's first part and on the chapter.
    [Fact]
    public void Pictures_of_where_a_chapter_starts_stand_before_the_objectives_on_its_first_part_and_on_the_chapter()
    {
        const string chapter = "aaaaaaaaaaaaaaaaaaaa0050", part = "aaaaaaaaaaaaaaaaaaaa0051";
        JsonObject Of(string file, bool start)
        {
            var picture = Picture(file, place: null);
            picture["quest"] = part;
            if (start)
                picture.Remove("objective");
            return picture;
        }
        var file = JsonNode.Parse(FileWith(new JsonArray(), new JsonArray(Of("File:Own.png", start: false))))!.AsObject();
        file["quests"] = new JsonArray(new JsonObject { ["id"] = chapter, ["story"] = true, ["name"] = "Test chapter", ["steps"] = new JsonArray(part) },
            new JsonObject { ["id"] = part, ["story"] = true, ["chapter"] = chapter });
        file[QuestCorrections.StartPictures] = new JsonArray(Of("File:Start.png", start: true));
        var data = Data(QuestCorrections.Apply(new Dictionary<string, ApiTask>(), file.ToJsonString(), GameMode.Pve));
        Assert.Equal([(QuestWiki.Start, "Start"), (Objective, "Own")], data.PictureSets(part).Select(s => (s.Objective, s.Pictures[0].Shown)));
        var onChapter = Assert.Single(data.PictureSets(chapter));
        Assert.Equal((chapter, QuestWiki.Start, chapter), (onChapter.Quest, onChapter.Objective, onChapter.Pictures[0].Quest));
        // Without an objective a record among the others stays left out, as an older app leaves it.
        Assert.Empty(QuestCorrections.Parse(FileWith(new JsonArray(), new JsonArray(Of("File:Start.png", start: true)))).Pictures);
    }

    [Theory]
    [InlineData("uploader")]
    [InlineData("licence")]
    [InlineData("filePage")]
    [InlineData("file")]
    [InlineData("page")]
    public void A_picture_without_its_credit_or_links_is_left_out(string field)
    {
        var missing = Picture("File:Made up b.png");
        missing.Remove(field);
        Assert.Empty(QuestCorrections.Parse(FileWith(new JsonArray(), new JsonArray(missing))).Pictures);
    }

    [Theory]
    [InlineData("http://escapefromtarkov.fandom.com/wiki/File:Made_up.png")]
    [InlineData("https://example.com/wiki/File:Made_up.png")]
    [InlineData("https://escapefromtarkov.fandom.com/wiki/Test_Alpha")]
    public void A_file_page_must_be_the_wikis_page_of_a_file(string address)
    {
        var picture = Picture("File:Made up.png");
        picture["filePage"] = address;
        Assert.Empty(QuestCorrections.Parse(FileWith(new JsonArray(), new JsonArray(picture))).Pictures);
    }

    [Fact]
    public void A_bad_record_leaves_the_facts_applying()
    {
        var bad = Picture("Not a file title");
        var result = QuestCorrections.Apply(QuestCorrectionsTests.Tasks(),
            FileWith(new JsonArray(new JsonObject { ["quest"] = 7 }), new JsonArray(bad), QuestCorrectionsTests.Entry("minLevel", JsonValue.Create(7))), GameMode.Pve);
        Assert.Null(result.Problem);
        Assert.Equal(7, result.Tasks[Quest].MinPlayerLevel);
        Assert.Empty(result.Briefs);
        Assert.Empty(result.Pictures);
    }

    [Fact]
    public void A_file_without_briefs_or_pictures_has_none() =>
        Assert.Empty(QuestCorrections.Parse(QuestCorrectionsTests.FileOf()).Pictures);
}
