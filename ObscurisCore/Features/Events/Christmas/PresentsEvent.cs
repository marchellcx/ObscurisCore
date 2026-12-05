using LabExtended.API;

using LabExtended.Core;
using LabExtended.Events;
using LabExtended.Utilities;
using LabExtended.Extensions;

using MapGeneration.Holidays;

using NiveraAPI.IO.Configs;

using ObscurisCore.Extensions;

using ObscurisCore.Scripting;
using ObscurisCore.Scripting.Internal;

using PRTS.Client.Profiles;

using LabExtended.API.Settings;

using System.Text;
using MEC;

namespace ObscurisCore.Features.Events.Christmas;

/// <summary>
/// Provides configuration and status information for the Christmas presents event.
/// </summary>
/// <remarks>The event remains inactive while disabled. It becomes active when enabled and either forced or
/// occurring during the Christmas holiday period.</remarks>
public static class PresentsEvent
{
    private static ScriptInfo script;
    private static ScriptFunction function;

    /// <summary>
    /// Gets or sets a value indicating whether the Christmas event is forced.
    /// </summary>
    [Config("christmas", "forced", "Whether the Christmas event is forced.")]
    public static bool IsForced;

    /// <summary>
    /// Indicates whether the Christmas event is disabled.
    /// </summary>
    [Config("christmas", "disabled", "Whether the Christmas event is disabled.")]
    public static bool IsDisabled = true;

    /// <summary>
    /// Gets or sets the script and function to execute for loot.
    /// </summary>
    [Config("christmas", "script", "The script and it's function to execute for loot.")]
    public static string Script = "xmas_script:executeLoot";

    /// <summary>
    /// Gets the tracker key for the Christmas event.
    /// </summary>
    [Config("christmas", "tracker-key", "The tracker key for the Christmas event.")]
    public static string TrackerKey = "Xmas_PresentsOpened";

    /// <summary>
    /// Gets or sets the chance for a player to unlock the Crusader Pistol.
    /// </summary>
    [Config("christmas", "crusader-unlock-chance", "The chance for a player to unlock the Crusader Pistol.")]
    public static float CrusaderUnlockChance = 0.05f;

    /// <summary>
    /// Gets or sets the key for the Crusader Pistol.
    /// </summary>
    [Config("christmas", "crusader-key", "The key for the Crusader Pistol.")]
    public static string CrusaderKey = "Xmas_CrusaderPistol";

    /// <summary>
    /// The key for tracking whether the Crusader Pistol has been used.
    /// </summary>
    [Config("christmas", "crusader-used-key", "The key for tracking if the Crusader Pistol has been used.")]
    public static string CrusaderUsedKey = "Xmas_CrusaderPistolUsed";

    /// <summary>
    /// The message displayed when a player unlocks the Crusader Pistol.
    /// </summary>
    [Config("christmas", "crusader-unlocked-message", "The message to display when a player unlocks the Crusader Pistol.")]
    public static string CrusaderUnlockedMessage = "You have unlocked the Crusader Pistol!";

    /// <summary>
    /// Gets a value indicating whether the Christmas event is active.
    /// </summary>
    public static bool IsActive => !IsDisabled && (IsForced || HolidayUtils.IsHolidayActive(HolidayType.Christmas));

    /// <summary>
    /// Gets the cache used to track the amount of opened presents.
    /// </summary>
    public static Dictionary<string, (string Nickname, int Amount)> TrackerCache = new();

    /// <summary>
    /// Caches Crusader Pistol players with their associated status.
    /// </summary>
    public static Dictionary<string, bool> CrusaderCache = new();

    /// <summary>
    /// Gets or sets the names of players that can spawn with the Crusader Pistol.
    /// </summary>
    public static HashSet<string> CrusaderAvailable = new();

    /// <summary>
    /// Gets or sets the leaderboard entries.
    /// </summary>
    public static List<(string Nickname, string UserId, int Amount)> Leaderboard = new(10);

    /// <summary>
    /// Gets or sets the StringBuilder containing the current leaderboard.
    /// </summary>
    public static StringBuilder CurrentLeaderboard = new();

    /// <summary>
    /// Executes the configured loot event for a player and attaches presents to generated loot pickups.
    /// </summary>
    /// <param name="player">The player to grant loot.</param>
    /// <param name="incrementTracker">Whether to increment the player's loot tracker after successful execution.</param>
    /// <returns>Whether the loot event executed successfully.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="player"/> is null or has no reference hub.</exception>
    public static bool GrantLoot(ExPlayer player, bool incrementTracker)
    {
        if (player?.ReferenceHub == null)
            throw new ArgumentNullException(nameof(player), "Player cannot be null.");

        ApiLog.Info("PresentsEvent", $"Granting loot to {player.ToLogString()}");

        if (script == null || function == null)
        {
            if (!Script.TrySplit(':', true, 2, out var parts))
            {
                ApiLog.Warn("PresentsEvent", $"Could not parse script name and function!");
                return false;
            }

            if (!ObscurisPlugin.Engine.Scripts.TryGetValue(parts[0], out var script))
            {
                ApiLog.Warn("PresentsEvent", $"Could not find script &3{parts[0]}&r!");
                return false;
            }

            if (!script.Functions.TryGetValue(parts[1], out var function))
            {
                ApiLog.Warn("PresentsEvent", $"Could not find function &3{parts[1]}&r in script &3{script.Name}&r!");
                return false;
            }

            PresentsEvent.script = script;
            PresentsEvent.function = function;
        }

        ObscurisPlugin.Engine.Execute(script, function, new(player), null, null);

        if (incrementTracker && ProfileModule.Singleton != null)
        {
            if (!TrackerCache.TryGetValue(player.UserId, out var curTracker))
            {
                SetTracker(player.Nickname, player.UserId, 1);
            }
            else
            {
                SetTracker(player.Nickname, player.UserId, curTracker.Amount + 1);
            }
        }

        if (!CrusaderCache.TryGetValue(player.UserId, out var crusaderUnlocked) || !crusaderUnlocked)
        {
            if (CrusaderUnlockChance > 0f && (CrusaderUnlockChance >= 100f || WeightUtils.GetBool(CrusaderUnlockChance)))
            {
                ApiLog.Debug("PresentsEvent", $"Player {player.ToLogString()} has unlocked the Crusader Pistol!");

                player.SendFormattedAlert(CrusaderUnlockedMessage, true, Elements.Alerts.AlertType.Info, 5f, "Crusader Pistol");

                SetCrusaderUsed(player.UserId, false);
                SetCrusaderUnlocked(player.UserId, true);
            }
        }

        return true;
    }

    /// <summary>
    /// Sets whether the Crusader Pistol is unlocked for a player.
    /// </summary>
    /// <remarks>Updates the in-memory state and persists the setting through the profile module.</remarks>
    /// <param name="userId">The identifier of the player.</param>
    /// <param name="status">True to unlock the Crusader Pistol; otherwise, false.</param>
    public static void SetCrusaderUnlocked(string userId, bool status)
    {
        ApiLog.Debug("PresentsEvent", $"Updating Crusader Pistol status for &3{userId}&r to {status.TrueColorFormatBool()}");

        if ((!CrusaderCache.TryGetValue(userId, out var curStatus) || !curStatus) && status)
            CrusaderAvailable.Add(userId);

        CrusaderCache[userId] = status;

        ProfileModule.Singleton?.CallCmdSetCustomData(userId, CrusaderKey, status.ToString(), result =>
        {
            if (result)
            {
                ApiLog.Debug("PresentsEvent", $"Successfully set Crusader Pistol status for player &3{userId}&r to {status.TrueColorFormatBool()}.");
            }
            else
            {
                ApiLog.Warn("PresentsEvent", $"Failed to set Crusader Pistol status for player &3{userId}&r!.");

                CrusaderCache[userId] = false;
            }
        });
    }

    /// <summary>
    /// Updates whether the Crusader Pistol is marked as used by a player.
    /// </summary>
    /// <remarks>Unavailable players are removed from the Crusader Pistol availability cache if the
    /// custom-data update fails.</remarks>
    /// <param name="userId">The identifier of the player.</param>
    /// <param name="status">Whether the Crusader Pistol is marked as used.</param>
    public static void SetCrusaderUsed(string userId, bool status)
    {
        ApiLog.Debug("PresentsEvent", $"Updating Crusader Pistol usage status for &3{userId}&r to {status.TrueColorFormatBool()}");

        if (status)
            CrusaderAvailable.Remove(userId);
        else if (CrusaderCache.TryGetValue(userId, out var crusaderUnlocked) && crusaderUnlocked)
            CrusaderAvailable.Add(userId);
            
        ProfileModule.Singleton?.CallCmdSetCustomData(userId, CrusaderUsedKey, status.ToString(), result =>
        {
            if (result)
            {
                ApiLog.Debug("PresentsEvent", $"Successfully set Crusader Pistol used status for player &3{userId}&r to {status.TrueColorFormatBool()}.");
            }
            else
            {
                ApiLog.Warn("PresentsEvent", $"Failed to set Crusader Pistol used status for player &3{userId}&r!.");

                CrusaderAvailable.Remove(userId);
            }
        });
    }

    /// <summary>
    /// Updates the tracker count for the specified player.
    /// </summary>
    /// <param name="userId">The identifier of the player.</param>
    /// <param name="trackerCount">The tracker count to set for the player.</param>
    public static void SetTracker(string nickname, string userId, int trackerCount)
    {
        ApiLog.Debug("PresentsEvent", $"Updating tracker for player &3{userId}&r to &1{trackerCount}&r.");

        TrackerCache[userId] = (nickname, trackerCount);

        ProfileModule.Singleton.CallCmdSetCustomData(userId, TrackerKey, trackerCount.ToString(), result =>
        {
            if (result)
            {
                TrackerCache[userId] = (nickname, trackerCount);

                if (ExPlayer.TryGetByUserId(userId, out var player) && player.TryGetMenu<PresentsMenu>(out var menu))
                    menu.UpdatePersonalCount(trackerCount);

                if (Leaderboard.Any(v => v.UserId == userId))
                    RefreshLeaderboard();

                ApiLog.Debug("PresentsEvent", $"Successfully updated tracker for player &3{userId}&r to &1{trackerCount}&r.");
            }
            else
            {
                ApiLog.Warn("PresentsEvent", $"Failed to update tracker for player &3{userId}&r!.");
            }
        });
    }

    /// <summary>
    /// Reloads tracker, crusader, and crusader availability state from profile custom data.
    /// </summary>
    public static void ReloadTrackers()
    {
        ApiLog.Info("Reloading trackers ..");

        TrackerCache.Clear();

        CrusaderCache.Clear();
        CrusaderAvailable.Clear();

        Leaderboard.Clear();
        CurrentLeaderboard.Clear();

        IEnumerator<float> AwaitConnection()
        {
            while (ProfileModule.Singleton == null)
                yield return Timing.WaitForOneFrame;

            ProfileModule.Singleton?.CallCmdGetAllData(result =>
            {
                if (result != null)
                {
                    try
                    {
                        ApiLog.Info("PresentsEvent", $"Downloaded &3{result.Count}&r profile(s)!");

                        foreach (var profile in result)
                        {
                            if (!string.IsNullOrEmpty(profile.UserId))
                            {
                                if (profile.CustomData.TryGetValue(TrackerKey, out var trackerValueRaw))
                                {
                                    if (!int.TryParse(trackerValueRaw, out var trackerValue))
                                    {
                                        ApiLog.Warn("PresentsEvent", $"Profile &3{profile.UserId}&r has an invalid tracker value, resetting to zero!");

                                        SetTracker(profile.Nickname, profile.UserId, 0);
                                    }
                                    else
                                    {
                                        TrackerCache[profile.UserId] = (profile.Nickname, trackerValue);

                                        ApiLog.Info("PresentsEvent", $"Saved opened presents value for &3{profile.UserId} {profile.Nickname}&r: &6{trackerValue}&r");
                                    }

                                    if (profile.CustomData.TryGetValue(CrusaderKey, out var crusaderValueRaw))
                                    {
                                        if (!bool.TryParse(crusaderValueRaw, out var crusaderStatus))
                                        {
                                            ApiLog.Warn("PresentsEvent", $"Profile &3{profile.UserId}&r has an invalid crusader status, resetting to false!");

                                            SetCrusaderUnlocked(profile.UserId, false);
                                        }
                                        else
                                        {
                                            CrusaderCache[profile.UserId] = crusaderStatus;

                                            ApiLog.Info("PResentsEvent", $"Saved crusader status for &3{profile.UserId} {profile.Nickname}&r: {crusaderStatus.TrueColorFormatBool()}");
                                        }
                                    }
                                    else
                                    {
                                        SetCrusaderUnlocked(profile.UserId, false);
                                    }

                                    if (!IsActive)
                                    {
                                        if (profile.CustomData.TryGetValue(CrusaderUsedKey, out var crusaderUsedRawValue))
                                        {
                                            if (!bool.TryParse(crusaderUsedRawValue, out var crusaderUsed))
                                            {
                                                ApiLog.Warn("PresentsEvent", $"Profile &3{profile.UserId}&r has an invalid crusader usage status, resetting to false!");

                                                SetCrusaderUsed(profile.UserId, false);
                                            }
                                            else
                                            {
                                                if (!crusaderUsed)
                                                {
                                                    CrusaderAvailable.Add(profile.UserId);
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }

                        RefreshLeaderboard();
                    }
                    catch (Exception ex)
                    {
                        ApiLog.Error("PresentsEvent", ex);
                    }
                }
                else
                {
                    ApiLog.Warn("PresentsEvent", $"Failed to download profile custom data!");
                }
            });
        }

        Timing.RunCoroutine(AwaitConnection());
    }

    /// <summary>
    /// Refreshes the leaderboard and updates it for each active player's presents menu.
    /// </summary>
    public static void RefreshLeaderboard()
    {
        Leaderboard.Clear();
        CurrentLeaderboard.Clear();

        var ordered = TrackerCache
            .OrderByDescending(kvp => kvp.Value.Amount)
            .Take(10);

        var position = 0;

        foreach (var kvp in ordered)
        {
            Leaderboard.Add((kvp.Value.Nickname, kvp.Key, kvp.Value.Amount));

            CurrentLeaderboard.AppendLine($"{(position++) + 1}. <color=yellow>{kvp.Value.Nickname}</color>: <color=red>{kvp.Value.Amount}</color>");
        }

        foreach (var player in ExPlayer.Players)
        {
            if (player?.ReferenceHub == null)
                continue;

            if (!player.TryGetMenu<PresentsMenu>(out var presentsMenu))
                continue;

            presentsMenu.UpdateLeaderboard(CurrentLeaderboard);
        }
    }

    private static void OnWaiting()
    {
        ReloadTrackers();
    }

    private static void Initialize()
    {
        if (IsActive)
        {
            ExRoundEvents.WaitingForPlayers += OnWaiting;

            SettingsManager.AddBuilder(new SettingsBuilder("Obscuris2026ChristmasMenu").WithMenu(() => new PresentsMenu()));
        }
    }
}