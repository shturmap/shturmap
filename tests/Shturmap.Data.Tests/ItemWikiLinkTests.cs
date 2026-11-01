using System.Text.Json;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Data.Tests;

// The stash desk's card links to an item's page on the wiki (owner, 2026-11-01: "When clicking on an icon in the desk view
// there should be a link to the wiki entry of the icon."; docs/DESIGN.md §4, *The stash desk*, *The card*): the address is
// the item file's `wikiLink`, read under the loader's camelCase names. Whether it is a link at all is Rules.OutsideLink's
// to say (DeskCardTests). Made-up ids and pages.
public class ItemWikiLinkTests
{
    // The shape of json.tarkov.dev's items payload, cut to what is read: an item with its page, one without the field, one
    // whose field is null, and a preset, which carries its gun's page.
    private const string Payload = """
        {"data":{"items":{
          "salewa-1":{"id":"salewa-1","types":["meds"],"wikiLink":"https://escapefromtarkov.fandom.com/wiki/Made-up_first_aid_kit"},
          "bolts-1":{"id":"bolts-1","types":["barter"]},
          "key-1":{"id":"key-1","types":["keys"],"wikiLink":null},
          "preset-1":{"id":"preset-1","types":["preset"],"wikiLink":"https://escapefromtarkov.fandom.com/wiki/Made-up_rifle"}
        }}}
        """;

    [Fact]
    public void An_items_wiki_page_is_read_from_the_item_file()
    {
        var items = JsonSerializer.Deserialize(Payload, ApiJsonContext.Default.ApiItemsEnvelope)!.Data!.Items!;
        Assert.Equal("https://escapefromtarkov.fandom.com/wiki/Made-up_first_aid_kit", items["salewa-1"].WikiLink);
        Assert.Null(items["bolts-1"].WikiLink);
        Assert.Null(items["key-1"].WikiLink);
        Assert.Equal("https://escapefromtarkov.fandom.com/wiki/Made-up_rifle", items["preset-1"].WikiLink);
    }
}
