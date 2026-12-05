using CustomPlayerEffects;

using LabExtended.API;

namespace ObscurisCore.Scripting;

public partial class ScriptEngine
{
    private void RegisterEffectFunctions()
    {
        RegisterFunction("player.enableEffect", 2, (context, args) => SetPlayerEffect(
            RequirePlayer(args[0], "player.enableEffect"),
            RequireString(args[1], "player.enableEffect"),
            1,
            0));

        RegisterFunction("player.disableEffect", 2, (context, args) => DisablePlayerEffect(
            RequirePlayer(args[0], "player.disableEffect"),
            RequireString(args[1], "player.disableEffect")));

        RegisterFunction("player.setEffect", 4, (context, args) => SetPlayerEffect(
            RequirePlayer(args[0], "player.setEffect"),
            RequireString(args[1], "player.setEffect"),
            RequireInt32(args[2], "player.setEffect"),
            RequireNumber(args[3], "player.setEffect")));
    }

    private static bool SetPlayerEffect(ExPlayer player, string effectName, int intensity, double duration)
    {
        if (intensity < 0 || intensity > byte.MaxValue)
            throw new ScriptRuntimeException("Status effect intensity must be between 0 and 255.");

        if (duration < 0 || duration > float.MaxValue)
            throw new ScriptRuntimeException("Status effect duration must be between 0 and the maximum supported duration.");

        var effect = GetPlayerEffect(player, effectName);

        effect.ServerSetState((byte)intensity, (float)duration);
        return true;
    }

    private static bool DisablePlayerEffect(ExPlayer player, string effectName)
    {
        var effect = GetPlayerEffect(player, effectName);
        var wasEnabled = effect.IsEnabled;

        effect.ServerDisable();
        return wasEnabled;
    }

    private static StatusEffectBase GetPlayerEffect(ExPlayer player, string effectName)
    {
        foreach (var effect in player.Effects.Effects)
            if (string.Equals(effect.Key.Name, effectName, StringComparison.OrdinalIgnoreCase))
                return effect.Value;

        throw new ScriptRuntimeException($"Player has no registered status effect named '{effectName}'.");
    }
}
