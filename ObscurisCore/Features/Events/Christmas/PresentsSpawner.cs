using LabExtended.Core;
using LabExtended.Events;

using NiveraAPI.IO.Configs;

using ObscurisCore.Features.Events.Christmas.Objects;
using ObscurisCore.Features.Rays;

using ObscurisCore.Utilities;
using ObscurisCore.Utilities.Configs;

using ProjectMER.Features;

using UnityEngine;

namespace ObscurisCore.Features.Events.Christmas;

/// <summary>
/// Manages the spawning of presents during Christmas events.
/// </summary>
public static class PresentsSpawner
{
    [Config("christmas", "present-spawn-attempts", "How many times to try to find a valid spawn location before giving up.")]
    private static int spawnAttempts
    {
        get => Dispatcher.SpawnAttempts;
        set => Dispatcher.SpawnAttempts = value;
    }

    [Config("christmas", "presents-per-room", "The maximum amount of presents in one room.")]
    private static int objectsPerRoom
    {
        get => Dispatcher.ObjectsPerRoom;
        set => Dispatcher.ObjectsPerRoom = value;
    }

    [Config("christmas", "presents-height", "The height of the present object.")]
    private static float objectHeight
    {
        get => Dispatcher.ObjectHeight;
        set => Dispatcher.ObjectHeight = value;
    }

    [Config("christmas", "presents-radius", "The radius of the present object.")]
    private static float objectRadius
    {
        get => Dispatcher.ObjectRadius;
        set => Dispatcher.ObjectRadius = value;
    }

    [Config("christmas", "presents-use-pocket-exit", "Whether to use Pocket Dimension Exit locations for present spawnpoints.")]
    private static bool usePocketExits
    {
        get => Dispatcher.UsePocketDimensionExit;
        set => Dispatcher.UsePocketDimensionExit = value;
    }

    [Config("christmas", "presents-spawn-prefix", "The prefix of the spawn location names.")]
    private static string spawnLocPrefix
    {
        get => Dispatcher.SpawnLocationPrefix;
        set => Dispatcher.SpawnLocationPrefix = value;
    }

    /// <summary>
    /// The Y-axis compensation applied to presents.
    /// </summary>
    [Config("christmas", "present-y-axis-compensation", "How much to compensate for the Y axis being a bit higher.")]
    public static float YAxisCompensation = 0.2f;

    /// <summary>
    /// Gets or sets the schematic name used for presents.
    /// </summary>
    [Config("christmas", "present-schematic", "Name of the schematic to use for presents.")]
    public static List<string> PresentSchematics = new()
    {
        "GiftBlue",
        "GiftGreen",
        "GiftRed",
        "GiftYellow"
    };

    /// <summary>
    /// Gets or sets the range of presents to spawn per round.
    /// </summary>
    [Config("christmas", "presents-per-round", "The range of presents to spawn per-round.")]
    public static Int32Range PresentsPerRound = new()
    {
        MinValue = 1,
        MaxValue = 10
    };

    /// <summary>
    /// Dispatches spawn operations.
    /// </summary>
    public static readonly SpawnDispatcher Dispatcher = new();

    /// <summary>
    /// Spawns a present at the specified position and rotation.
    /// </summary>
    /// <param name="position">The world position at which to spawn the present.</param>
    /// <param name="rotation">The orientation at which to spawn the present.</param>
    public static void SpawnPresent(Vector3 position, Quaternion rotation)
    {
        if (YAxisCompensation > 0f)
            position.y -= YAxisCompensation;

        var schematicName = PresentSchematics.RandomItem();

        if (!ObjectSpawner.TrySpawnSchematic(schematicName, position, rotation, out var schematic))
        {
            ApiLog.Error("PresentsSpawner", $"Failed to spawn schematic &1{schematicName}&r!");
            return;
        }

        schematic.gameObject.AddObject(new PresentBoxObject() { Schematic = schematic });
    }

    private static void OnRoundStarted()
    {
        if (!PresentsEvent.IsActive)
            return;

        var count = PresentsPerRound.GetRandom();

        ApiLog.Info("PresentsSpawner", $"Spawning &3{count}&r present(s)!");

        if (count < 1)
            return;

        var spawned = Dispatcher.TrySpawnObjects(count, SpawnPresent);

        ApiLog.Info("PresentsSpawner", $"Spawned &2{spawned}&r / &1{count}&r present(s)!");
    }

    private static void Initialize()
    {
        ExRoundEvents.Started += OnRoundStarted;
    }
}