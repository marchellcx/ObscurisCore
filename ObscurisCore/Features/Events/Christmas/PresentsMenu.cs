using LabExtended.API.Settings;
using LabExtended.API.Settings.Menus;
using LabExtended.API.Settings.Entries;

using System.Text;

namespace ObscurisCore.Features.Events.Christmas;

/// <summary>
/// Represents the menu for the Obscuris Christmas 2026 event.
/// </summary>
public class PresentsMenu : SettingsMenu
{
    /// <summary>
    /// Gets the custom identifier for the Obscuris Christmas 2026 menu.
    /// </summary>
    public override string CustomId { get; } = "ObscurisChristmas2026Menu";

    /// <summary>
    /// Gets the formatted header for the Christmas event menu.
    /// </summary>
    public override string Header { get; } = "<b><color=green>🎄</color></b> | <color=red>VÁNOČNÍ EVENT</color>";

    /// <summary>
    /// Gets or sets the text area that displays the personal count.
    /// </summary>
    public SettingsTextArea PersonalCountText;

    /// <summary>
    /// Gets or sets the text area used for leaderboard settings.
    /// </summary>
    public SettingsTextArea LeaderboardText;

    /// <summary>
    /// Updates the personal count of collected gifts displayed to the player.
    /// </summary>
    /// <param name="newCount">The number of collected gifts.</param>
    public void UpdatePersonalCount(int newCount)
    {
        if (Player?.ReferenceHub != null && PersonalCountText != null)
        {
            PersonalCountText.SendText($"<color=red>🎁</color> | Počet nasbíraných dárků: <color=yellow>{newCount}</color>");
        }
    }

    /// <summary>
    /// Updates the leaderboard text.
    /// </summary>
    /// <remarks>No update occurs if the player or leaderboard display is unavailable.</remarks>
    /// <param name="sb">The text to display on the leaderboard.</param>
    public void UpdateLeaderboard(StringBuilder sb)
    {
        if (Player?.ReferenceHub != null && LeaderboardText != null)
        {
            LeaderboardText.SendText(sb.ToString());
        }
    }

    /// <summary>
    /// Builds the personal Christmas gift-count menu entry.
    /// </summary>
    /// <param name="settings">The settings collection to which the menu entry is added.</param>
    public override void BuildMenu(List<SettingsEntry> settings)
    {
        var count = 0;

        if (Player?.ReferenceHub != null && !string.IsNullOrEmpty(Player.UserId) && PresentsEvent.TrackerCache.TryGetValue(Player.UserId, out var amount))
            count = amount.Amount;

        settings.WithEntry(PersonalCountText = SettingsTextArea.Create("ObscurisChristmas2026Menu_PersonalCount", $"<color=red>🎁</color> | Počet nasbíraných dárků: <color=yellow>{count}</color>", string.Empty));
        settings.WithEntry(LeaderboardText = SettingsTextArea.Create("ObscurisChristmas2026Menu_Leaderboard", PresentsEvent.CurrentLeaderboard.Length > 0 ? PresentsEvent.CurrentLeaderboard.ToString() : "Neaktivní leaderboard.", string.Empty));
    }
}