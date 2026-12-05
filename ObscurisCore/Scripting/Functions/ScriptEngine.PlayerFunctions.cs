using ObscurisCore.Extensions;

namespace ObscurisCore.Scripting;

public partial class ScriptEngine
{
    private void RegisterPlayerFunctions()
    {
        RegisterFunction("player.getNickname", 1, (context, args) => RequirePlayer(args[0], "player.getNickname").Nickname);
        RegisterFunction("player.getUserId", 1, (context, args) => RequirePlayer(args[0], "player.getUserId").UserId);
        RegisterFunction("player.isAlive", 1, (context, args) => RequirePlayer(args[0], "player.isAlive").IsAlive);
        RegisterFunction("player.isSCP", 1, (context, args) => RequirePlayer(args[0], "player.isSCP").IsSCP);
        RegisterFunction("player.isTutorial", 1, (context, args) => RequirePlayer(args[0], "player.isTutorial").IsTutorial);

        RegisterFunction("player.sendMessage", 2, (context, args) =>
        {
            var player = RequirePlayer(args[0], "player.sendMessage");

            if (args[1] is not string message)
                throw new ScriptRuntimeException("player.sendMessage expects a string message.");

            player.SendConsoleMessage(message);
            return null;
        });

        RegisterFunction("player.sendAlert", 2, (context, args) =>
        {
            var player = RequirePlayer(args[0], "player.sendAlert");

            if (args[1] is not string message)
                throw new ScriptRuntimeException("player.sendAlert expects a string message.");

            player.SendFormattedAlert(message, true);
            return null;
        });

        RegisterFunction("players.get", 1, (context, args) => GetPlayerAtIndex(RequireInteger(args[0], "players.get")));
        RegisterFunction("playerData.get", 2, (context, args) => PlayerStorage.TryGet(RequirePlayer(args[0], "playerData.get"), RequireString(args[1], "playerData.get"), out var value) ? value : null);

        RegisterFunction("playerData.set", 3, (context, args) =>
        {
            PlayerStorage.Set(RequirePlayer(args[0], "playerData.set"), RequireString(args[1], "playerData.set"), args[2]);
            return null;
        });

        RegisterFunction("playerData.increment", 3, (context, args) => PlayerStorage.Increment(RequirePlayer(args[0], "playerData.increment"), RequireString(args[1], "playerData.increment"), RequireNumber(args[2], "playerData.increment")));
        RegisterFunction("playerData.contains", 2, (context, args) => PlayerStorage.Contains(RequirePlayer(args[0], "playerData.contains"), RequireString(args[1], "playerData.contains")));
        RegisterFunction("playerData.remove", 2, (context, args) => PlayerStorage.Remove(RequirePlayer(args[0], "playerData.remove"), RequireString(args[1], "playerData.remove")));
    }
}