using System.Xml.Linq;

namespace Shturmap.Core.Tests;

/// <summary>
/// The order of the quest details' sections (docs/QUESTVIEW.md §8, §15; owner, 2026-12-22): what to bring stands over the raid
/// brief and every picture, so it is in view without scrolling; in a raid what to keep stands over the open objectives. The
/// reading and Tab order are the same, as the sections are one column. Read from QuestDetailsPane.xaml, which the app compiles.
/// </summary>
public class QuestPaneOrderTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Fact]
    public void What_to_bring_stands_over_the_brief_and_what_to_keep_over_the_objectives()
    {
        var pane = XDocument.Load(Path.Combine(RepositoryRoot(), "src", "Shturmap.App", "Controls", "QuestDetailsPane.xaml"));
        var body = pane.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "Body");
        var sections = body.Elements().Select(e => (string?)e.Attribute(X + "Name")).OfType<string>().ToList();
        Assert.Equal(["BringSection", "BriefHost", "KeepSection", "StartSection", "ObjectivesSection", "NoGear", "NeedsSection", "UnlocksSection",
            "NotesSection", "LinksRow", "MoreSection"], sections);
        // Nothing but the head stands over it.
        Assert.Equal("BringSection", (string?)body.Elements().ElementAt(1).Attribute(X + "Name"));
        // No section jumps the order for the keyboard.
        Assert.DoesNotContain(body.Elements(), e => e.Attribute("TabIndex") is not null);
    }

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Shturmap.slnx")))
                return dir.FullName;
        }
        throw new InvalidOperationException("Repository root not found.");
    }
}
