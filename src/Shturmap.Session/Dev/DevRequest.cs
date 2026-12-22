#if DEVTOOLS
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Core.Logs;

namespace Shturmap.Session.Dev;

/// <summary>What only the window knows of what it shows, for a request's state (<see cref="DevRequest.StateOf"/>).</summary>
public sealed record DevRequestView
{
    /// <summary>Plan, Desk, Quests or Raid.</summary>
    public string View { get; init; } = "";

    public string Floor { get; init; } = "";

    public double Zoom { get; init; }

    /// <summary>The quest in the pane, by its id; null with the pane closed.</summary>
    public string? Quest { get; init; }

    /// <summary>The details as the pane lays them out: the quest's, or those of the quest opened as a step in it.</summary>
    public QuestDetails? Details { get; init; }

    /// <summary>What is unfolded in the pane and the quest list.</summary>
    public IReadOnlyList<string> Expanded { get; init; } = [];

    /// <summary>What the developer script's "pane", "quests", "cards" and "lit" say of the window.</summary>
    public string Pane { get; init; } = "";

    public string Quests { get; init; } = "";

    public string Cards { get; init; } = "";

    public string Lit { get; init; } = "";

    /// <summary>The raid's line and clock in the status bar and the rail.</summary>
    public string Raid { get; init; } = "";

    /// <summary>"1600×900 DIP at ×1.5".</summary>
    public string Window { get; init; } = "";

    public string TextSize { get; init; } = "";
}

/// <summary>
/// F11 in a developer build (docs/DESIGN.md §8, "Developer aids", *Requests*): what Shturmap shows, its state and the
/// developer's words, as three files in a folder of their own in the data folder's <see cref="FolderName"/>, for a coding
/// agent to read. The files stay on the PC. The state holds to the diagnostics' rules: no profile or account id, no
/// player's name, no path into the user's folder, none of the player's notes.
/// </summary>
/// <param name="TakenAt">When the key was pressed (local time).</param>
/// <param name="Picture">The window as a PNG.</param>
public sealed record DevRequest(DateTime TakenAt, byte[] Picture, JsonObject State)
{
    public const string FolderName = "requests";
    public const string PictureFile = "window.png";
    public const string StateFile = "state.json";
    public const string RequestFile = "request.md";

    /// <summary>How many of the app log's last lines the state holds.</summary>
    public const int LogLines = 50;

    /// <summary>How many of the last readings' file names it holds.</summary>
    public const int LastReadings = 5;

    // Read by people and agents, not by a browser: "×" and "é" stand as they are.
    private static readonly JsonSerializerOptions Readable = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The line put on the clipboard, to give to an agent.</summary>
    public static string ClipboardLine(string folder) => "Shturmap request: " + folder;

    /// <summary>
    /// The state as the window and the session's snapshot have it. Ids of quests stand in fields of their own; in the log's
    /// lines every id is cut, as in the diagnostics (<see cref="Redact"/>).
    /// </summary>
    /// <param name="diagnostics"><see cref="Diagnostics.Build"/>'s text: its lines before the app log are taken.</param>
    /// <param name="readings">The readings log's files, newest first.</param>
    /// <param name="profile">The user's profile folder, written as %USERPROFILE%.</param>
    public static JsonObject StateOf(SessionSnapshot s, DevRequestView view, DateTime takenAt, string version, string build, string diagnostics,
        IEnumerable<string> readings, IReadOnlyList<string> logTail, string? profile)
    {
        JsonObject Named(string id) => new() { ["id"] = id, ["name"] = NameOf(s, id) };
        return new JsonObject
        {
            ["taken"] = takenAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            ["shturmap"] = $"{version} ({build})",
            ["view"] = view.View,
            ["mode"] = s.Mode.ToString(),
            ["map"] = s.Map is { } map
                ? new JsonObject { ["key"] = map.NormalizedName, ["name"] = map.Name, ["floor"] = view.Floor, ["zoom"] = Math.Round(view.Zoom, 3) }
                : null,
            ["window"] = view.Window,
            ["textSize"] = view.TextSize,
            ["language"] = GameSession.Describe(s.Language.Choice),
            ["quest"] = view.Quest is { } quest ? Named(quest) : null,
            ["details"] = view.Details is { } details ? DetailsOf(details) : null,
            ["expanded"] = Strings(view.Expanded),
            ["marked"] = new JsonObject(s.PicksByMap.Where(p => p.Value.Count > 0).OrderBy(p => p.Key, StringComparer.Ordinal)
                .Select(p => KeyValuePair.Create(p.Key, (JsonNode?)new JsonArray([.. p.Value.Order(StringComparer.Ordinal).Select(Named)])))),
            ["raid"] = new JsonObject
            {
                ["phase"] = s.Raid.Phase.ToString(), ["side"] = s.Raid.Side.ToString(), ["map"] = s.RaidMap?.NormalizedName,
                ["startedAt"] = s.Raid.RaidStartedAt?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), ["shown"] = view.Raid,
            },
            ["story"] = StoryOf(s, view.Details?.Card.QuestId ?? view.Quest),
            ["pane"] = view.Pane,
            ["questView"] = view.Quests,
            ["cards"] = view.Cards,
            ["lit"] = view.Lit,
            ["lastReadings"] = Strings(readings.Take(LastReadings)),
            ["diagnostics"] = Strings(diagnostics.ReplaceLineEndings("\n").Split("\n\n")[0].Split('\n')),
            ["log"] = Strings(logTail.TakeLast(LogLines).Select(line => Redact.Text(line, profile))),
        };
    }

    /// <summary>The request as its file has it: the words, what was shown, and the files beside it.</summary>
    public static string Text(string words, JsonObject state)
    {
        string? Name(string key) => state[key] is JsonObject o ? $"{o["name"]} ({o["id"]})" : null;
        var text = new StringBuilder();
        void Fact(string name, string? value)
        {
            if (!string.IsNullOrEmpty(value))
                text.Append("- ").Append(name).Append(": ").AppendLine(value);
        }
        text.AppendLine("# Shturmap request").AppendLine().AppendLine(words.Trim()).AppendLine();
        text.AppendLine("## What was shown").AppendLine();
        Fact("Taken", (string?)state["taken"]);
        Fact("Shturmap", (string?)state["shturmap"]);
        Fact("View", $"{state["view"]}, {state["mode"]}");
        Fact("Map", state["map"] is JsonObject map ? $"{map["name"]}, {map["floor"]}" : null);
        Fact("Quest in the pane", Name("quest"));
        // A step opened inside the pane, or a quest the pane shows in another's place.
        if ((string?)state["details"]?["id"] is { } shown && shown != (string?)state["quest"]?["id"])
            Fact("Opened in it", Name("details"));
        Fact("Unfolded", state["expanded"] is JsonArray { Count: > 0 } expanded ? string.Join(", ", expanded.Select(e => (string?)e)) : null);
        Fact("Cards open over it", (string?)state["cards"] is { } cards and not "none" ? cards : null);
        Fact("Raid", (string?)state["raid"]?["shown"]);
        text.AppendLine().AppendLine("## Files").AppendLine();
        Fact(PictureFile, "the window at that moment, drawn by Shturmap itself");
        Fact(StateFile, "what it showed in full, with the app log's last lines");
        return text.ToString();
    }

    /// <summary>Writes the three files into a new folder under <paramref name="root"/>, named after the time; its path.</summary>
    public string Save(string root, string words)
    {
        var folder = FreeFolder(root, TakenAt);
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, PictureFile), Picture);
        File.WriteAllText(Path.Combine(folder, StateFile), State.ToJsonString(Readable) + Environment.NewLine);
        File.WriteAllText(Path.Combine(folder, RequestFile), Text(words, State));
        return folder;
    }

    /// <summary>"2026-01-01 12-00-00", or "2026-01-01 12-00-00 (2)" where one of that second is there.</summary>
    public static string FreeFolder(string root, DateTime at)
    {
        var name = Path.Combine(root, at.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture));
        var folder = name;
        for (var n = 2; Directory.Exists(folder); n++)
            folder = $"{name} ({n})";
        return folder;
    }

    private static string? NameOf(SessionSnapshot s, string id) =>
        s.Data is { } data && data.Tasks.TryGetValue(id, out var task) ? QuestFacts.Of(data).Labels.GetValueOrDefault(id) ?? task.Name : null;

    private static JsonArray Strings(IEnumerable<string> lines) => new([.. lines.Select(l => (JsonNode?)l)]);

    // The details' words as the pane says them, so what is missing on screen can be told from what the data lacks.
    private static JsonObject DetailsOf(QuestDetails d) => new()
    {
        ["id"] = d.Card.QuestId,
        ["name"] = d.Name,
        ["state"] = d.State,
        ["facts"] = d.Facts,
        ["unseen"] = d.Unseen,
        ["progress"] = d.Progress?.State,
        ["objectives"] = ObjectivesOf(d.Card.Objectives),
        ["parts"] = new JsonArray([.. d.Parts.Select(p => new JsonObject
        {
            ["id"] = p.Link.QuestId, ["name"] = p.Link.Text, ["mark"] = p.Link.Mark.ToString(), ["state"] = p.State, ["mapNote"] = p.MapNote,
            ["unseen"] = p.Unseen, ["objectives"] = ObjectivesOf(p.Objectives),
        })]),
    };

    private static JsonArray ObjectivesOf(IEnumerable<CardObjective> objectives) => new([.. objectives.Select(o => new JsonObject
    {
        ["id"] = o.ObjectiveId, ["kind"] = o.Kind.ToString(), ["text"] = o.Text, ["where"] = o.Where, ["done"] = o.Done,
    })]);

    // The chapter the shown quest is or belongs to: its kept reading and its parts' states as read, in play order.
    private static JsonObject? StoryOf(SessionSnapshot s, string? quest)
    {
        if (s.Data is not { } data || quest is null)
            return null;
        var facts = QuestFacts.Of(data);
        var chapter = facts.Chapters.ContainsKey(quest) ? quest : facts.ChapterOf.GetValueOrDefault(quest);
        if (chapter is null)
            return null;
        var state = s.Story.Of(chapter);
        return new JsonObject
        {
            ["id"] = chapter,
            ["name"] = NameOf(s, chapter),
            ["freshness"] = state.Freshness.ToString(),
            ["readAt"] = state.Record?.ShotAt.ToString("yyyy-MM-dd HH:mm:ss'Z'", CultureInfo.InvariantCulture),
            ["raidsSince"] = state.RaidsSince,
            ["drift"] = state.Drift,
            ["parts"] = new JsonArray([.. facts.Chapters[chapter].Select(part => new JsonObject
            {
                ["id"] = part, ["name"] = NameOf(s, part), ["read"] = state.Record?.Parts.TryGetValue(part, out var read) == true ? read.ToString() : null,
                ["state"] = s.Quests.TryGetValue(part, out var now) ? now.State.ToString() : null,
            })]),
        };
    }
}
#endif
