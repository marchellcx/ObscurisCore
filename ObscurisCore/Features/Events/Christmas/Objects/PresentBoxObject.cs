using AdminToys;

using ObscurisCore.Features.Audio.Clips;
using ObscurisCore.Features.Rays.Objects;

using ProjectMER.Features.Objects;

using NiveraAPI.IO.Configs;

using UnityEngine;

using MEC;

using LabExtended.Core.Configs.Objects;

using LabExtended.API;

using ObscurisCore.Extensions;

using LabExtended.Core;
using LabExtended.Extensions;

namespace ObscurisCore.Features.Events.Christmas.Objects;

/// <summary>
/// Represents an interactable present box that grants loot when opened.
/// </summary>
public class PresentBoxObject : InteractableRayObject
{
    [Config("christmas", "present-box-interactable-scale", "The scale of the interactable collider for the present.")]
    private static YamlVector3 intScale = new YamlVector3(0.5f, 0.5f, 0.5f);

    [Config("christmas", "present-box-interactable-duration", "The duration of the interaction for the present.")]
    private static float intDuration = 1f;
    
    [Config("christmas", "present-box-interactable-shape", "The shape of the interactable collider for the present.")]
    private static InvisibleInteractableToy.ColliderShape intShape = InvisibleInteractableToy.ColliderShape.Box;

    [Config("christmas", "present-box-top-object-name", "Name of the Present Box Cover object.")]
    private static string boxObjectName = "GiftBox";

    [Config("christmas", "present-box-object-name", "Name of the Present Box object.")]
    private static string boxTopObjectName = "GiftTop";

    [Config("christmas", "present-box-top-float-speed", "A step in the Y axis for the present's top.")]
    private static float topFloatSpeed = 0.1f;

    [Config("christmas", "present-box-top-float-amplitude", "The amplitude (or height) of the box top float.")]
    private static float topFloatAmplitude = 0.2f;

    [Config("christmas", "present-box-randomize-colors", "Whether to randomize colors of the gift box.")]
    private static bool randomizeColors = true;

    [Config("christmas", "present-box-color-groups", "Color groups to use for randomization.")]
    private static List<List<string>> colorGroups = new()
    {
        new()
        {
            "Cube",
            "Cube (1)",
            "Cube (2)",
            "Cube (3)",
            "Cube (4)",
            "Cube (14)"
        },

        new()
        {
            "Cube (5)",
            "Cube (6)",
            "Cube (9)",
            "Cube (10)",
            "Cube (15)",
            "Cube (16)",
            "Cylinder",
            "Cylinder (1)"
        }
    };

    [Config("christmas", "present-box-audio-clips", "Audio clips for the present box.")]
    private static ClipConfig<PresentBoxClips> audioClips = new()
    {
        Clips = new()
        {
            [PresentBoxClips.Ambience] = new()
            {
                new()
                {
                    Name = "Ambience.mp3"
                }
            },

            [PresentBoxClips.Interaction] = new()
            {
                new()
                {
                    Name = "Interaction.mp3"
                }
            }
        },

        Cooldowns = new()
        {
            [PresentBoxClips.Ambience] = 0f,
            [PresentBoxClips.Interaction] = 0f
        }
    };

    private Vector3 boxNormalPos = default;
    
    /// <summary>
    /// Gets or sets the scale of the interactable.
    /// </summary>
    public override Vector3 InteractableScale
    {
        get => intScale.Vector;
        set => intScale = new(value);
    }

    /// <summary>
    /// Gets or sets the duration of the interaction.
    /// </summary>
    public override float InteractionDuration
    {
        get => intDuration;
        set => intDuration = value;
    }

    /// <summary>
    /// Gets or sets the collider shape used for interaction.
    /// </summary>
    public override InvisibleInteractableToy.ColliderShape InteractableShape
    {
        get => intShape;
        set => intShape = value;
    }

    /// <summary>
    /// Gets or sets the base object contained in the present box.
    /// </summary>
    public AdminToyBase? BoxObject;

    /// <summary>
    /// Gets or sets the administrative toy positioned on top of the box.
    /// </summary>
    public AdminToyBase? BoxTopObject;

    /// <summary>
    /// Gets or sets the schematic object.
    /// </summary>
    public SchematicObject? Schematic;

    /// <summary>
    /// Gets or sets the clip manager for present box clips.
    /// </summary>
    public ClipManager<PresentBoxClips> Clips;

    /// <summary>
    /// Initializes the box object and box top object from the configured schematic.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when the schematic is not set or does not contain the required box and box top admin toys.</exception>
    public override void Start()
    {
        base.Start();

        if (Schematic == null)
            throw new InvalidOperationException($"The Schematic field must be set before adding this object!");

        foreach (var adminToy in Schematic.AdminToyBases)
        {
            if (BoxObject == null && adminToy.name == boxObjectName)
                BoxObject = adminToy;
            else if (BoxTopObject == null && adminToy.name == boxTopObjectName)
                BoxTopObject = adminToy;
            else if (adminToy is PrimitiveObjectToy primitiveObjectToy)
                primitiveObjectToy.NetworkPrimitiveFlags = PrimitiveFlags.Visible;

            if (adminToy is PrimitiveObjectToy primitive)
                primitive.NetworkIsStatic = false;
        }

        if (BoxObject == null)
            throw new InvalidOperationException($"The Schematic is missing a box object admin toy named {boxObjectName}");

        if (BoxTopObject == null)
            throw new InvalidOperationException($"The Schematic is missing a box top object admin toy named {boxTopObjectName}");

        boxNormalPos = Schematic.Position;

        Clips = new(audioClips, BoxObject.transform);
        Clips.PlayRandomClip(PresentBoxClips.Ambience);

        SpawnInteractable(Position, Rotation);

        if (randomizeColors)
        {
            foreach (var group in colorGroups)
            {
                var color = UnityEngine.Random.ColorHSV().FixPrimitiveColor();

                foreach (var obj in group)
                {
                    if (!Schematic.AdminToyBases.TryGetFirst(x => x.name == obj, out var toy))
                    {
                        ApiLog.Warn("PresentBoxObject", $"Could not randomize color of object &1{obj}&r: not found!");
                        continue;
                    }

                    if (toy is not PrimitiveObjectToy primitiveObjectToy)
                    {
                        ApiLog.Warn("PresentBoxObject", $"Could not randomize color of object &1{obj}&r: not a primitive!");
                        continue;
                    }

                    primitiveObjectToy.NetworkMaterialColor = color;
                }
            }
        }
    }

    /// <summary>
    /// Destroys the present box object and releases its associated animation, schematic, animator, and box references.
    /// </summary>
    public override void Destroy()
    {
        base.Destroy();

        DestroyInteractable();

        if (Schematic != null)
            Schematic.Destroy();
        
        Schematic = null;

        BoxObject = null;
        BoxTopObject = null;

        Clips?.Destroy();
        Clips = null!;
    }

    /// <summary>
    /// Stops the active animation and starts the box top animation for the player.
    /// </summary>
    /// <param name="player">The player who is searching the present box.</param>
    public override void OnSearching(ExPlayer player)
    {
        base.OnSearching(player);

        Clips.PlayRandomClip(PresentBoxClips.Interaction);
    }

    /// <summary>
    /// Handles the cancellation of a search by stopping the active animation and resetting the box lid.
    /// </summary>
    /// <param name="player">The player whose search was aborted.</param>
    public override void OnSearchAborted(ExPlayer player)
    {
        base.OnSearchAborted(player);

        Schematic.Position = boxNormalPos;

        Clips.PlayRandomClip(PresentBoxClips.Ambience);
    }

    /// <summary>
    /// Handles player interaction by granting loot and destroying the present box.
    /// </summary>
    /// <param name="player">The player who interacted with the present box.</param>
    public override void OnInteracted(ExPlayer player)
    {
        base.OnInteracted(player);

        if (!PresentsEvent.GrantLoot(player, true))
            return;

        Destroy();
    }

    /// <summary>
    /// Updates the present box and plays ambience or interaction audio as appropriate.
    /// </summary>
    /// <remarks>No audio clips are played while the clip collection is already playing.</remarks>
    public override void LateUpdate()
    {
        base.LateUpdate();

        if (InteractingPlayer != null)
        {
            Schematic.Position = Schematic.Position.Float(boxNormalPos.y, topFloatSpeed, topFloatAmplitude);
            Schematic.Rotation = Schematic.Rotation.Rotate(90f);
        }
        else if (Schematic.Position != boxNormalPos)
        {
            Schematic.Position = boxNormalPos;
        }

        if (Clips != null)
        {
            if (Clips.IsPlaying)
                return;

            if (InteractingPlayer == null)
                Clips.PlayRandomClip(PresentBoxClips.Ambience);
            else
                Clips.PlayRandomClip(PresentBoxClips.Interaction);
        }
    }
}