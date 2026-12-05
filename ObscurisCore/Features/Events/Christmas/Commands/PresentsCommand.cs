using LabExtended.Commands;
using LabExtended.Commands.Interfaces;

using ObscurisCore.Features.Rays;

using MapGeneration;

using UnityEngine;

using LabExtended.API;
using LabExtended.Commands.Attributes;
using ObscurisCore.Features.Events.Christmas.Objects;

namespace ObscurisCore.Features.Events.Christmas.Commands;

/// <summary>
/// Provides server commands for managing presents from the Christmas event.
/// </summary>
/// <remarks>Supports deleting, teleporting, spawning, listing, and interacting with presents.</remarks>
[Command("presents", "Příkazy pro správu dárků z Christmas eventu.")]
public class PresentsCommand : CommandBase, IServerSideCommand
{
    [CommandOverload("delete", "Smaže dárek.", null)]
    private void Delete(
        [CommandParameter("ID", "ID dárku ke smazání (-1 jsou všechny)")] int id = -1)
    {
        if (id < 0)
        {
            var count = RayManager.RemoveAllObjects<PresentBoxObject>();

            Ok($"Smazáno &3{count}&r dárků.");
        }
        else
        {
            if (!RayManager.TryGetById<PresentBoxObject>(id, out var present))
            {
                Fail($"Dárek s ID &3{id}&r nebyl nalezen.");
                return;
            }

            if (present.Component.RemoveObject(present))
            {
                Ok($"Dárek s ID &3{id}&r byl smazán.");
            }
            else
            {
                Fail($"Nepodařilo se smazat dárek s ID &3{id}&r!");
            }
        }
    }

    [CommandOverload("tp", "Teleportuje hráče k dárku.", null)]
    private void Teleport(
        [CommandParameter("ID", "ID dárku")] int id, 
        [CommandParameter("Hráč", "Hráč kterého teleportovat.")] ExPlayer? player = null)
    {
        if (!RayManager.TryGetById<PresentBoxObject>(id, out var present))
        {
            Fail($"Dárek s ID &3{id}&r nebyl nalezen.");
            return;
        }

        player ??= Sender;
        player.Position.Set(present.Position);

        Ok($"Hráč {player.ToCommandString()} teleportován k dárku ID &3{present.Component.Id}&r");
    }

    [CommandOverload("spawn", "Spawne nový dárek.", null)]
    private void Spawn(
        [CommandParameter(ParserType = typeof(ExPlayer), ParserProperty = "Position.Position")]
        [CommandParameter("Pozice", "Pozice kde spawnout dárek.")]
        Vector3 position)
    {
        PresentsSpawner.SpawnPresent(position, Quaternion.identity);

        Ok($"Spawnut dárek na pozici &3{position.ToPreciseString()}&r!");
    }

    [CommandOverload("list", "Zobrazí seznam všech dárků.", null)]
    private void List()
    {
        var presents = RayManager.GetAllObjects<PresentBoxObject>();

        if (presents.Count < 1)
        {
            Fail($"Nespawnuli se žádné objekty.");
        }
        else
        {
            Ok(x =>
            {
                x.AppendLine();
                x.AppendLine($"{presents.Count} dárků:");

                foreach (var present in presents)
                {
                    if (present.Position.TryGetRoom(out var room))
                    {
                        x.AppendLine($"[&1{present.Schematic.Name}&r - &1{present.Component.Id}&r] &3{room.Name}&r (&6{room.Zone}&r) - {present.Position.ToPreciseString()} ({Vector3.Distance(present.Position, Sender.Position)}m)");
                    }
                    else
                    {
                        x.AppendLine($"[&1{present.Schematic.Name}&r - &1{present.Component.Id}&r] {present.Position.ToPreciseString()} ({Vector3.Distance(present.Position, Sender.Position)}m)");
                    }
                }
            });
        }
    }

    [CommandOverload("use", "Spustí interakci s dárkem.", null)]
    private void Use(
        [CommandParameter("ID", "ID komponentu")] int id,
        [CommandParameter("Hráč", "Hráč který dárek použije.")] ExPlayer? player = null)
    {
        if (!RayManager.TryGetById<PresentBoxObject>(id, out var present))
        {
            Fail($"Dárek s ID &3{id}&r nebyl nalezen.");
            return;
        }

        player ??= Sender;

        present.OnInteracted(player);

        Ok($"Spuštěna interakce s dárkem ID &3{present.Component.Id}&r pro hráče {player.ToCommandString()}!");
    }
}