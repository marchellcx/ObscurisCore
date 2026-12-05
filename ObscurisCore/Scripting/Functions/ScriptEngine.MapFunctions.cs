using InventorySystem.Items.Pickups;
using InventorySystem.Items.ThrowableProjectiles;

using LabExtended.API;
using LabExtended.Extensions;

using MEC;

using Mirror;

using ObscurisCore.Extensions;
using ObscurisCore.Utilities;

using UnityEngine;

namespace ObscurisCore.Scripting;

public partial class ScriptEngine
{
    private static Dictionary<ushort, CoroutineHandle> floatingPickups = new();
    private static Dictionary<ushort, CoroutineHandle> rotatingPickups = new();

    private void RegisterMapFunctions()
    {
        RegisterFunction("map.getPickups", 0, (context, args) => GetPickupSerials());
        RegisterFunction("map.getPickup", 1, (context, args) => GetPickupBySerial(RequireInt32(args[0], "map.getPickup")));
        RegisterFunction("map.deletePickup", 1, (context, args) => DeletePickup(args[0]));

        RegisterFunction("map.floatPickup", 3, (context, args) => FloatPickup(
            (ushort)RequireNumber(args[0], "map.floatPickup"),
            RequireNumber(args[1], "map.floatPickup"),
            RequireNumber(args[2], "map.floatPickup")));

        RegisterFunction("map.rotatePickup", 3, (context, args) => RotatePickup(
            (ushort)RequireNumber(args[0], "map.rotatePickup"),
            RequireNumber(args[1], "map.rotatePickup")));

        RegisterFunction("map.spawnPickup", 4, (context, args) => SpawnPickup(
            RequireString(args[0], "map.spawnPickup"),
            RequireNumber(args[1], "map.spawnPickup"),
            RequireNumber(args[2], "map.spawnPickup"),
            RequireNumber(args[3], "map.spawnPickup")));

        RegisterFunction("map.spawnProjectile", 9, (context, args) => SpawnProjectile(
            RequireString(args[0], "map.spawnProjectile"),
            RequireNumber(args[1], "map.spawnProjectile"),
            RequireNumber(args[2], "map.spawnProjectile"),
            RequireNumber(args[3], "map.spawnProjectile"),
            RequireNumber(args[4], "map.spawnProjectile"),
            RequireNumber(args[5], "map.spawnProjectile"),
            RequireNumber(args[6], "map.spawnProjectile"),
            RequireNumber(args[7], "map.spawnProjectile"),
            RequireNumber(args[8], "map.spawnProjectile")));

        RegisterFunction("map.deleteProjectile", 1, (context, args) => DeleteProjectile(args[0]));
    }

    private static List<object?> GetPickupSerials()
    {
        var serials = new List<object?>();

        foreach (var pickup in ExMap.Pickups)
            if (pickup != null)
                serials.Add((double)pickup.Info.Serial);

        return serials;
    }

    private static ItemPickupBase GetPickupBySerial(int serial)
    {
        foreach (var pickup in ExMap.Pickups)
            if (pickup != null && pickup.Info.Serial == serial)
                return pickup;

        throw new ScriptRuntimeException($"No map pickup with serial {serial} exists.");
    }

    private static bool DeletePickup(object? value)
    {
        var pickup = value switch
        {
            ItemPickupBase itemPickup => itemPickup,

            _ => GetPickupBySerial(RequireInt32(value, "map.deletePickup"))
        };

        if (pickup == null)
            throw new ScriptRuntimeException("map.deletePickup cannot delete a destroyed pickup.");

        pickup.DestroySelf();
        return true;
    }

    private static double SpawnPickup(string itemName, double x, double y, double z)
    {
        var position = new Vector3(
            RequireMapFloat(x, "map.spawnPickup"), 
            RequireMapFloat(y, "map.spawnPickup"),
            RequireMapFloat(z, "map.spawnPickup"));

        if (!ItemHelper.TrySpawnCustomOrBaseItem(itemName, position, Vector3.one, Quaternion.identity, out var pickup) || pickup == null)
            throw new ScriptRuntimeException($"Could not spawn pickup '{itemName}'.");

        return pickup.Info.Serial;
    }

    private static ThrownProjectile SpawnProjectile(string itemName, double x, double y, double z, double velocityX, double velocityY, double velocityZ, double force, double fuse)
    {
        var position = new Vector3(
            RequireMapFloat(x, "map.spawnProjectile"), 
            RequireMapFloat(y, "map.spawnProjectile"),
            RequireMapFloat(z, "map.spawnProjectile"));

        var velocity = new Vector3(
            RequireMapFloat(velocityX, "map.spawnProjectile"), 
            RequireMapFloat(velocityY, "map.spawnProjectile"),
            RequireMapFloat(velocityZ, "map.spawnProjectile"));

        var projectileForce = RequireMapFloat(force, "map.spawnProjectile");
        var projectileFuse = RequireMapFloat(fuse, "map.spawnProjectile");

        if (projectileForce < 0 || projectileFuse < 0)
            throw new ScriptRuntimeException("spawnProjectile force and fuse must be non-negative.");

        if (Enum.TryParse<ItemType>(itemName, true, out var itemType) && Enum.IsDefined(typeof(ItemType), itemType))
        {
            var projectile = ExMap.SpawnProjectile(itemType, position, Vector3.one, velocity, Quaternion.identity, projectileForce, projectileFuse);
            return projectile ?? throw new ScriptRuntimeException($"Could not spawn projectile '{itemName}'.");
        }

        if (ItemHelper.TrySpawnCustomOrBaseProjectile(itemName, position, Vector3.one, velocity, Quaternion.identity, projectileForce, out var customProjectile) && customProjectile != null)
        {
            return customProjectile;
        }

        throw new ScriptRuntimeException($"Could not spawn projectile '{itemName}'.");
    }

    private static float RequireMapFloat(double value, string functionName)
    {
        if (value < -float.MaxValue || value > float.MaxValue)
            throw new ScriptRuntimeException($"{functionName} expects values within the supported Unity float range.");

        return (float)value;
    }

    private static bool DeleteProjectile(object? value)
    {
        if (value is not ThrownProjectile projectile)
            throw new ScriptRuntimeException("map.deleteProjectile expects a projectile returned by map.projectile.spawn.");

        if (projectile == null)
            throw new ScriptRuntimeException("map.deleteProjectile cannot delete a destroyed projectile.");

        NetworkServer.Destroy(projectile.gameObject);
        return true;
    }

    private static bool FloatPickup(ushort pickupSerial, double speed, double amplitude)
    {
        if (!ExMap.Pickups.TryGetFirst(p => p != null && p.Info.Serial == pickupSerial, out var pickup))
            throw new ScriptRuntimeException($"map.floatPickup could not find pickup &3{pickupSerial}&r");

        if (floatingPickups.TryGetValue(pickupSerial, out var coroutine))
            Timing.KillCoroutines(coroutine);

        IEnumerator<float> FloatCoroutine()
        {
            var serial = pickup.Info.Serial;
            var yAxis = pickup.Position.y;

            while (pickup != null && ExRound.IsRunning)
            {
                pickup.Position = pickup.Position.Float(yAxis, (float)speed, (float)amplitude);
                yield return Timing.WaitForOneFrame;
            }

            floatingPickups.Remove(serial);
        }

        floatingPickups[pickupSerial] = Timing.RunCoroutine(FloatCoroutine());
        return true;
    }

    private static bool RotatePickup(ushort pickupSerial, double angle)
    {
        if (!ExMap.Pickups.TryGetFirst(p => p != null && p.Info.Serial == pickupSerial, out var pickup))
            throw new ScriptRuntimeException($"map.floatPickup could not find pickup &3{pickupSerial}&r");

        if (rotatingPickups.TryGetValue(pickupSerial, out var coroutine))
            Timing.KillCoroutines(coroutine);

        IEnumerator<float> RotateCoroutine()
        {
            var serial = pickup.Info.Serial;
            var yAxis = pickup.Position.y;

            while (pickup != null && ExRound.IsRunning)
            {
                pickup.Rotation = pickup.Rotation.Rotate((float)angle);
                yield return Timing.WaitForOneFrame;
            }

            rotatingPickups.Remove(serial);
        }

        rotatingPickups[pickupSerial] = Timing.RunCoroutine(RotateCoroutine());
        return true;
    }

    private static void OnWaiting()
    {
        rotatingPickups.Clear();
        floatingPickups.Clear();
    }
}
