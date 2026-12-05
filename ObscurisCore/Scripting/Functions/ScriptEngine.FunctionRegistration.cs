namespace ObscurisCore.Scripting;

public partial class ScriptEngine
{
    /// <summary>
    /// Registers the standard player, collection, map, inventory, and status-effect functions.
    /// </summary>
    /// <remarks>Call once during engine setup, before loading or validating scripts.</remarks>
    public void RegisterStandardFunctions()
    {
        RegisterPlayerFunctions();
        RegisterCollectionFunctions();
        RegisterMapFunctions();
        RegisterInventoryFunctions();
        RegisterEffectFunctions();
        RegisterServerFunctions();
    }
}