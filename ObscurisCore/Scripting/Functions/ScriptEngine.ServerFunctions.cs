using LabExtended.Core;

namespace ObscurisCore.Scripting;

public partial class ScriptEngine
{
    private void RegisterServerFunctions()
    {
        RegisterFunction("server.info", 2, (contxt, args) => Info(RequireString(args[0], "server.info"), RequireString(args[1], "server.info")));
        RegisterFunction("server.warn", 2, (contxt, args) => Info(RequireString(args[0], "server.warn"), RequireString(args[1], "server.warn")));
        RegisterFunction("server.error", 2, (contxt, args) => Info(RequireString(args[0], "server.error"), RequireString(args[1], "server.error")));
        RegisterFunction("server.debug", 2, (contxt, args) => Info(RequireString(args[0], "server.debug"), RequireString(args[1], "server.debug")));
    }

    private bool Info(string source, string message)
    {
        ApiLog.Info($"Scripts / &2{source}&r", message);
        return true;
    }

    private bool Warn(string source, string message)
    {
        ApiLog.Info($"Scripts / &3{source}&r", message);
        return true;
    }

    private bool Error(string source, string message)
    {
        ApiLog.Info($"Scripts / &1{source}&r", message);
        return true;
    }

    private bool Debug(string source, string message)
    {
        ApiLog.Info($"Scripts / &6{source}&r", message);
        return true;
    }
}