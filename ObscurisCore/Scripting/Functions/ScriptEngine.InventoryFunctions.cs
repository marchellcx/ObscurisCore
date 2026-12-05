using LabExtended.API;
using LabExtended.Extensions;

using ObscurisCore.Utilities;

using UnityEngine;

namespace ObscurisCore.Scripting;

public partial class ScriptEngine
{
    private void RegisterInventoryFunctions()
    {
        RegisterFunction("vector.x", 1, (context, args) => RequireVector3(args[0], "vector.x").x);
        RegisterFunction("vector.y", 1, (context, args) => RequireVector3(args[0], "vector.x").y);
        RegisterFunction("vector.z", 1, (context, args) => RequireVector3(args[0], "vector.x").z);

        RegisterFunction("player.position", 1, (context, args) => Position(RequirePlayer(args[0], "player.position")));

        RegisterFunction("player.addAmmo", 3, (context, args) => AddAmmo(
            RequirePlayer(args[0], "player.addAmmo"),
            RequireString(args[1], "player.addAmmo"),
            RequireInt32(args[2], "player.addAmmo")));

        RegisterFunction("player.setAmmo", 3, (context, args) => AddAmmo(
            RequirePlayer(args[0], "player.setAmmo"),
            RequireString(args[1], "player.setAmmo"),
            RequireInt32(args[2], "player.setAmmo")));

        RegisterFunction("player.addItem", 2, (context, args) => AddInventoryItem(
            RequirePlayer(args[0], "player.addItem"),
            RequireString(args[1], "player.addItem")));

        RegisterFunction("player.removeItem", 2, (context, args) => RemoveInventoryItem(
            RequirePlayer(args[0], "player.removeItem"),
            RequireInt32(args[1], "player.removeItem")));

        RegisterFunction("player.removeAllItems", 2, (context, args) => RemoveInventoryItems(
            RequirePlayer(args[0], "player.removeAllItems"),
            RequireString(args[1], "player.removeAllItems")));

        RegisterFunction("player.clearInventory", 1, (context, args) => ClearInventory(RequirePlayer(args[0], "player.clearInventory")));
    }

    private static Vector3 Position(ExPlayer player)
        => player.Position;

    private static bool AddAmmo(ExPlayer player, string ammoName, int amount)
    {
        if (Enum.TryParse<ItemType>(ammoName, true, out var ammoType))
        {
            if (!ammoType.IsAmmo())
                throw new ScriptRuntimeException($"{ammoType} is not a valid ammo type!");

            player.Ammo.AddAmmo(ammoType, (ushort)amount);
            return true;
        }

        player.Ammo.AddCustomAmmo(ammoName, amount);
        return true;
    }

    private static bool SetAmmo(ExPlayer player, string ammoName, int amount)
    {
        if (Enum.TryParse<ItemType>(ammoName, true, out var ammoType))
        {
            if (!ammoType.IsAmmo())
                throw new ScriptRuntimeException($"{ammoType} is not a valid ammo type!");

            player.Ammo.SetAmmo(ammoType, (ushort)amount);
            return true;
        }

        player.Ammo.SetCustomAmmo(ammoName, amount);
        return true;
    }

    private static double AddInventoryItem(ExPlayer player, string itemName)
    {
        if (!ItemHelper.TryAddCustomOrBaseItem(player, itemName, out var item) || item == null)
            throw new ScriptRuntimeException($"Could not add inventory item '{itemName}' for player '{player.UserId}'.");

        return item.ItemSerial;
    }

    private static bool RemoveInventoryItem(ExPlayer player, int serial)
    {
        var item = player.Inventory.Items.FirstOrDefault(candidate => candidate.ItemSerial == serial);

        if (item == null)
            return false;

        player.Inventory.RemoveItem(item);
        return true;
    }

    private static double RemoveInventoryItems(ExPlayer player, string itemName)
    {
        if (!Enum.TryParse<ItemType>(itemName, true, out var itemType) || !Enum.IsDefined(typeof(ItemType), itemType))
            throw new ScriptRuntimeException($"Unknown base item type '{itemName}'.");

        var items = player.Inventory.Items.Where(item => item.ItemTypeId == itemType).ToArray();

        foreach (var item in items)
            player.Inventory.RemoveItem(item);

        return items.Length;
    }

    private static object? ClearInventory(ExPlayer player)
    {
        player.Inventory.Clear();
        return null;
    }

    private static Vector3 RequireVector3(object? value, string functionName)
    {
        if (value is not Vector3 vector)
            throw new ScriptRuntimeException($"{functionName} is expecting a Vector");

        return vector;
    }
}
