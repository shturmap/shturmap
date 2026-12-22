#if DEVTOOLS
using Microsoft.UI.Xaml;

namespace Shturmap.App.Controls;

public sealed partial class QuestDetailsPane
{
    /// <summary>What stands unfolded in the details, for a request's state (MainWindow.Request).</summary>
    internal IReadOnlyList<string> DevUnfolded()
    {
        var unfolded = new List<string>();
        if (DoneObjectives.Count > 0 && DoneRows.Visibility == Visibility.Visible)
            unfolded.Add($"done objectives ({DoneObjectives.Count})");
        if (MorePanel.Visibility == Visibility.Visible)
            unfolded.Add("needs, unlocks, notes and links");
        if (ItemChoices().Count(c => c.Children[^1].Visibility == Visibility.Visible) is > 0 and var lists)
            unfolded.Add($"item lists ({lists})");
        return unfolded;
    }
}
#endif
