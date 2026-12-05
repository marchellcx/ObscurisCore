using AdminToys;

using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;

using LabExtended.API;
using LabExtended.API.Toys;

using Mirror;

using UnityEngine;

namespace ObscurisCore.Features.Rays.Objects;

/// <summary>
/// Represents a ray object that creates and manages an interactable toy.
/// </summary>
public class InteractableRayObject : RayObject
{
    /// <summary>
    /// Gets the spawned interactable instance.
    /// </summary>
    public InteractableToy InteractableToy { get; private set; }

    /// <summary>
    /// Gets the scale of the interctable toy.
    /// </summary>
    public virtual Vector3 InteractableScale { get; set; } = Vector3.one;

    /// <summary>
    /// Gets the minimum duration of the interaction.
    /// </summary>
    public virtual float InteractionDuration { get; set; } = 0.5f;

    /// <summary>
    /// Gets the shape of the collider.
    /// </summary>
    public virtual InvisibleInteractableToy.ColliderShape InteractableShape { get; set; } = InvisibleInteractableToy.ColliderShape.Box;

    public ExPlayer? InteractingPlayer { get; private set; }

    /// <summary>
    /// Spawns the toy.
    /// </summary>
    /// <param name="parent">The parent of the toy.</param>
    /// <returns>true if the toy was spawned.</returns>
    public bool SpawnInteractable(Vector3 position, Quaternion rotation, Transform? parent = null)
    {
        if (InteractableToy?.Base != null)
            return false;

        InteractableToy = new(position, rotation)
        {
            Scale = InteractableScale,
            Shape = InteractableShape,
            InteractionDuration = InteractionDuration,
            IsLocked = false
        };

        InteractableToy.Transform.parent = parent;

        PlayerEvents.SearchedToy += _OnSearched;
        PlayerEvents.SearchingToy += _OnSearching;
        PlayerEvents.SearchToyAborted += _OnSearchAborted;

        PlayerEvents.InteractedToy += _OnInteracted;

        return true;
    }

    /// <summary>
    /// Spawns the toy.
    /// </summary>
    /// <param name="parent">The parent of the toy.</param>
    /// <returns>true if the toy was spawned.</returns>
    public bool SpawnInteractable(Transform? parent = null)
    {
        if (InteractableToy?.Base != null)
            return false;

        InteractableToy = new(parent?.position ?? Vector3.zero, parent?.rotation ?? Quaternion.identity)
        {
            Scale = InteractableScale,
            Shape = InteractableShape,
            InteractionDuration = InteractionDuration,
            IsLocked = false
        };

        InteractableToy.Transform.parent = parent;

        PlayerEvents.SearchedToy += _OnSearched;
        PlayerEvents.SearchingToy += _OnSearching;
        PlayerEvents.SearchToyAborted += _OnSearchAborted;

        PlayerEvents.InteractedToy += _OnInteracted;

        return true;
    }

    /// <summary>
    /// Spawns the toy.
    /// </summary>
    /// <param name="parent">The parent of the toy.</param>
    /// <returns>true if the toy was spawned.</returns>
    public bool SpawnInteractable(NetworkIdentity? parent = null)
    {
        if (InteractableToy?.Base != null)
            return false;

        InteractableToy = new()
        {
            Scale = InteractableScale,
            Shape = InteractableShape,
            InteractionDuration = InteractionDuration,
            IsLocked = false
        };

        InteractableToy.Parent = parent;

        PlayerEvents.SearchedToy += _OnSearched;
        PlayerEvents.SearchingToy += _OnSearching;
        PlayerEvents.SearchToyAborted += _OnSearchAborted;

        PlayerEvents.InteractedToy += _OnInteracted;

        return true;
    }

    /// <summary>
    /// Destroys the toy.
    /// </summary>
    /// <returns>true if the toy was destroyed</returns>
    public bool DestroyInteractable()
    {
        if (InteractableToy?.Base != null)
        {
            PlayerEvents.SearchedToy -= _OnSearched;
            PlayerEvents.SearchingToy -= _OnSearching;
            PlayerEvents.SearchToyAborted -= _OnSearchAborted;

            PlayerEvents.InteractedToy -= _OnInteracted;

            InteractableToy.Delete();
            InteractableToy = null!;

            return true;
        }

        return false;
    }

    /// <summary>
    /// Called when the player starts searching.
    /// </summary>
    /// <param name="player">The player performing the search.</param>
    public virtual void OnSearching(ExPlayer player) { }

    /// <summary>
    /// Called when a search is aborted.
    /// </summary>
    /// <param name="player">The player whose search was aborted.</param>
    public virtual void OnSearchAborted(ExPlayer player) { }

    /// <summary>
    /// Gets called once a player interacts with the toy.
    /// </summary>
    public virtual void OnInteracted(ExPlayer player) { }

    private void _OnSearchAborted(PlayerSearchToyAbortedEventArgs args)
    {
        if (args.Interactable?.Base == null
            || InteractableToy?.Base == null
            || InteractableToy.Base != args.Interactable.Base)
            return;

        if (args.Player is not ExPlayer player)
            return;

        OnSearchAborted(player);

        InteractingPlayer = null;
    }

    private void _OnSearching(PlayerSearchingToyEventArgs args)
    {
        if (args.Interactable?.Base == null
            || InteractableToy?.Base == null
            || InteractableToy.Base != args.Interactable.Base)
            return;

        if (args.Player is not ExPlayer player)
            return;

        OnSearching(player);

        InteractingPlayer = player;
    }

    private void _OnInteracted(PlayerInteractedToyEventArgs args)
    {
        if (args.Interactable?.Base == null
            || InteractableToy?.Base == null
            || InteractableToy.Base != args.Interactable.Base)
            return;

        if (args.Player is not ExPlayer player)
            return;

        OnInteracted(player);

        InteractingPlayer = null;
    }

    private void _OnSearched(PlayerSearchedToyEventArgs args)
    {
        if (args.Interactable?.Base == null
            || InteractableToy?.Base == null
            || InteractableToy.Base != args.Interactable.Base)
            return;

        if (args.Player is not ExPlayer player)
            return;

        OnInteracted(player);

        InteractingPlayer = null;
    }
}