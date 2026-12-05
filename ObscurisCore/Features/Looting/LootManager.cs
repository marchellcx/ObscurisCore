using System.Collections.ObjectModel;

using InventorySystem.Items;
using InventorySystem.Items.Firearms.Ammo;
using InventorySystem.Items.Usables.Scp330;
using InventorySystem.Items.ThrowableProjectiles;

using LabExtended.API;

using LabExtended.Core;
using LabExtended.Utilities;
using LabExtended.Extensions;

using ObscurisCore.Extensions;
using ObscurisCore.Features.Looting.Configs;

using InventorySystem.Items.Pickups;

namespace ObscurisCore.Features.Looting;

/// <summary>
/// Provides methods and data structures for managing loot tables
/// and executing loot-related functionalities, such as spawning items
/// or running custom loot functions.
/// </summary>
public static class LootManager
{
    private static Dictionary<string, LootFunction> functions = new();
    
    /// <summary>
    /// Gets a read-only dictionary of all registered loot tables.
    /// </summary>
    public static ReadOnlyDictionary<string, List<LootTable>> Tables { get; private set; }
    
    /// <summary>
    /// Gets a read-only dictionary of all registered loot functions.
    /// </summary>
    public static ReadOnlyDictionary<string, LootFunction> Functions { get; private set; }

    /// <summary>
    /// Executes the table associated with the specified prefix for the target player.
    /// </summary>
    /// <param name="target">The player for whom to execute the table.</param>
    /// <param name="prefix">The prefix used to find the table to execute.</param>
    /// <param name="items">The optional items to pass to the table execution.</param>
    /// <param name="pickups">The optional item pickups to pass to the table execution.</param>
    /// <param name="projectiles">The optional thrown projectiles to pass to the table execution.</param>
    /// <returns>true if the table execution succeeds; otherwise, false if the prefix is empty, no table is found, or execution
    /// fails.</returns>
    public static bool ExecutePrefixedEntry(ExPlayer target, string prefix, List<ItemBase>? items = null, List<ItemPickupBase>? pickups = null, List<ThrownProjectile>? projectiles = null)
    {
        if (string.IsNullOrEmpty(prefix))
            return false;

        var table = GetPrefixedTable(prefix);

        if (!table.HasValue)
            return false;

        return ExecuteTable(target, table.Value, items, pickups, projectiles);
    }

    /// <summary>
    /// Executes the loot table associated with the specified entry for the target player.
    /// </summary>
    /// <param name="target">The player for whom the entry is executed.</param>
    /// <param name="entry">The name or identifier of the entry to execute.</param>
    /// <param name="items">The item collection passed to the executed loot table.</param>
    /// <param name="pickups">The item pickup collection passed to the executed loot table.</param>
    /// <param name="projectiles">The thrown projectile collection passed to the executed loot table.</param>
    /// <returns><see langword="true"/> if the entry exists and the loot table executes successfully; otherwise, <see
    /// langword="false"/>.</returns>
    public static bool ExecuteEntry(ExPlayer target, string entry, List<ItemBase>? items = null, List<ItemPickupBase>? pickups = null, List<ThrownProjectile>? projectiles = null)
    {
        if (string.IsNullOrEmpty(entry))
            return false;
        
        var table = GetTable(entry);

        if (!table.HasValue)
            return false;

        return ExecuteTable(target, table.Value, items, pickups, projectiles);
    }

    /// <summary>
    /// Executes the configured loot table for a player.
    /// </summary>
    /// <remarks>Loot entries that fail during execution stop further processing and return <see
    /// langword="false"/>.</remarks>
    /// <param name="target">The player for whom the loot table is executed.</param>
    /// <param name="table">The loot table to execute.</param>
    /// <param name="items">The list that receives generated inventory items.</param>
    /// <param name="pickups">The list that receives spawned item pickups.</param>
    /// <param name="projectiles">The list that receives spawned projectiles.</param>
    /// <returns><see langword="true"/> when every loot entry executes successfully; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="target"/> or <paramref name="table"/> is null, or when the loot table items are
    /// null.</exception>
    public static bool ExecuteTable(ExPlayer target, LootTable table, List<ItemBase>? items = null, List<ItemPickupBase>? pickups = null, List<ThrownProjectile>? projectiles = null)
    {
        if (target?.ReferenceHub == null)
            throw new ArgumentNullException(nameof(target), "Player cannot be null.");

        if (table.Items == null)
            throw new ArgumentNullException(nameof(table.Items), "Table items cannot be null.");

        foreach (var item in table.Items)
        {
            try
            {
                if (item.IsAmmo && item.Type.IsAmmo())
                {
                    if (item.SpawnOnGround)
                    {
                        var pickup = ExMap.SpawnItem<AmmoPickup>(item.Type, target.Position, item.Scale, target.Rotation);

                        if (pickup != null)
                        {
                            pickup.NetworkSavedAmmo = (ushort)item.Amount;

                            pickups?.Add(pickup);
                        }
                    }
                    else
                    {
                        target.Ammo.AddAmmo(item.Type, (ushort)item.Amount);
                    }
                }
                else if (item.IsItem && item.Type != ItemType.None)
                {
                    for (var x = 0; x < item.Amount; x++)
                    {
                        if (item.SpawnOnGround || target.Inventory.ItemCount >= 8)
                        {
                            if (item.FuseTime > 0f && item.Type.TryGetItemPrefab(out var prefab) && prefab is ThrowableItem)
                            {
                                var projectile = ExMap.SpawnProjectile(item.Type, target.Position, item.Scale, (item.UsePlayerVelocity ? target.Velocity : item.Velocity), target.Rotation, item.ThrowForce, item.FuseTime);

                                if (projectile != null)
                                {
                                    projectiles?.Add(projectile);
                                }
                            }
                            else
                            {
                                var pickup = ExMap.SpawnItem<ItemPickupBase>(item.Type, target.Position, item.Scale, target.Rotation);

                                if (pickup != null)
                                {
                                    pickups?.Add(pickup);
                                }
                            }
                        }
                        else
                        {
                            var addedItem = target.Inventory.AddItem(item.Type, ItemAddReason.AdminCommand);

                            if (addedItem != null)
                            {
                                items?.Add(addedItem);
                            }
                        }
                    }
                }
                else if (item.IsCandy && item.CandyType != CandyKindID.None)
                {
                    for (var x = 0; x < item.Amount; x++)
                    {
                        Scp330Bag.TryAddCandy(target.ReferenceHub, item.CandyType);
                    }
                }
                else if (item.IsCustomItem && item.CustomItem != null)
                {
                    for (var x = 0; x < item.Amount; x++)
                    {
                        if (item.SpawnOnGround || target.Inventory.ItemCount >= 8)
                        {
                            var pickup = item.CustomItem.SpawnItem(target.Position, target.Rotation);

                            if (pickup != null)
                            {
                                pickups?.Add(pickup);
                            }
                        }
                        else
                        {
                            var addedItem = item.CustomItem.AddItem(target);

                            if (addedItem != null)
                            {
                                items?.Add(addedItem);
                            }
                        }
                    }
                }
                else if (item.IsAction && item.Function != null)
                {
                    item.Function(target, item.Args ?? Array.Empty<string>());
                }

                foreach (var kvp in item.Scripts)
                {
                    ObscurisPlugin.Engine.Execute(kvp.Key, kvp.Value, new(target), null, null);
                }
            }
            catch (Exception ex)
            {
                ApiLog.Error("LootManager", $"Error while executing loot item:\n{ex}");
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Gets a loot table matching the specified prefix.
    /// </summary>
    /// <remarks>Loot table keys are matched using ordinal, case-insensitive prefix comparison.</remarks>
    /// <param name="prefix">The prefix used to find matching loot tables.</param>
    /// <returns>The matching loot table selected by weight, or <see langword="null"/> when no match is found.</returns>
    public static LootTable? GetPrefixedTable(string prefix)
    {
        if (string.IsNullOrEmpty(prefix))
            return null;

        var entries = Tables
            .Where(kvp => kvp.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .SelectMany(kvp => kvp.Value)
            .ToList();

        if (entries.Count < 1)
        {
            ApiLog.Error("LootManager", $"Could not find loot tables for prefix &1{prefix}&r");
            return null;
        }

        var table = entries.GetRandomWeighted(t => t.Weight);
        
        if (table.Items?.Count < 1)
        {
            ApiLog.Error("LootManager", $"Selected table for prefix &1{prefix}&r does not contain any items!");
            return null;
        }

        return table;
    }
    
    /// <summary>
    /// Retrieves a loot table associated with the specified entry identifier.
    /// </summary>
    /// <param name="entry">The unique identifier of the loot entry to search for. Cannot be null or empty.</param>
    /// <returns>
    /// The selected loot table associated with the provided entry identifier,
    /// or null if no valid loot table is found.
    /// </returns>
    public static LootTable? GetTable(string entry)
    {
        if (string.IsNullOrEmpty(entry))
            return null;

        if (!Tables.TryGetValue(entry, out var list) || list?.Count < 1)
        {
            ApiLog.Error("LootManager", $"Could not find loot tables for entry &1{entry}&r");
            return null;
        }

        var table = list.GetRandomWeighted(t => t.Weight);

        if (table.Items?.Count < 1)
        {
            ApiLog.Error("LootManager", $"Selected table for &1{entry}&r does not contain any items!");
            return null;
        }

        return table;
    }
    
    /// <summary>
    /// Registers a new loot function with the specified identifier and implementation.
    /// </summary>
    /// <param name="id">The unique identifier for the loot function. Cannot be null or empty.</param>
    /// <param name="function">The delegate representing the loot function implementation. Cannot be null.</param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when the <paramref name="id"/> is null or empty, or when <paramref name="function"/> is null.
    /// </exception>
    public static void RegisterFunction(string id, LootFunction function)
    {
        if (string.IsNullOrEmpty(id))
            throw new ArgumentNullException(nameof(id));
        
        if (function == null)
            throw new ArgumentNullException(nameof(function));
        
        functions[id] = function;
    }
    
    private static void Initialize()
    {
        Functions = new(functions);
        
        var path = FileUtils.CreatePath(ObscurisPlugin.RootDirectory, "loot_tables.txt");

        void WriteExample()
        {
            File.WriteAllText(path,
                $"# This file contains all loot tables used by features in ObscurisCore\n" +
                $"# Lines starting with a hashtag are ignored, the file will never be overwritten by the plugin\n" +
                $"# Any parsing errors will be logged to the console and the associated table will be skipped\n" +
                $"# Arguments are split by spaces, you can use quotation marks to make parsing ignore these\n" +
                $"# Every line must start with a number representing the weight of the table\n" +
                $"# Lines that do NOT begin with numbers are treated as the start of a new entry\n" +
                $"# Entry names should be the same as the intended feature requires them to be.\n" +
                $"# Loot tables support item IDs, custom item IDs and custom action IDs defined by other plugins\n" +
                $"# Anything after the action's ID is treated as a parameter for the action until the next empty space\n" +
                $"# Parameters for items: ItemID:Amount:SpawnOnGround:Scale\n" +
                $"# Parameters for explosive items: ItemID:Amount:SpawnOnGround:Scale:FuseTime:ThrowForce:Velocity (set Velocity to true to use player's current velocity)" +
                $"# Parameters for custom items: CustomItemID:Amount:SpawnOnGround\n" +
                $"# Parameters for functions: FunctionID:Amount:Arguments\n" +
                $"# Amount = integer number\n" +
                $"# SpawnOnGround = true / false (will not be added if the target's inventory is full when set to false)\n" +
                $"# Scale = item scale vector (X,Y,Z)\n" +
                $"# FuseTime = seconds till explosion\n" +
                $"# ThrowForce = throw velocity multiplier (number)\n" +
                $"# Velocity = player velocity vector (direction and speed the item will be thrown in) (X,Y,Z)\n" +
                $"# Arguments = a list of strings split by comma\n" +
                $"# Formatting:\n" +
                $"ExampleEntryName\n" +
                $"30 ItemID:2:false ActionID:1 CustomItemID:2:true");
        }
        
        if (!File.Exists(path))
        {
            WriteExample();
        }
        else
        {
            var lines = File.ReadAllLines(path);

            if (lines.Length == 0)
            {
                WriteExample();
            }
            else
            {
                ApiLog.Debug("LootManager", "Parsing loot tables ...");
             
                var dict = new Dictionary<string, List<LootTable>>();
                
                float? curEntryWeight = null;
                string? curEntryName = null;

                List<LootItem>? curItems = null;

                void SaveTable()
                {
                    if (!string.IsNullOrEmpty(curEntryName) 
                        && curEntryWeight != null
                        && curItems?.Count > 0)
                    {
                        if (!dict.TryGetValue(curEntryName, out var list))
                            dict.Add(curEntryName, list = new());
                            
                        list.Add(new(curEntryWeight.Value, curItems.AsReadOnly()));
                            
                        ApiLog.Debug("LootManager", $"Added a table to entry &1{curEntryName}&r (&1{curEntryWeight.Value}&r) with &3{curItems.Count}&r item(s)");

                        curItems = null;
                        curEntryName = null;
                        curEntryWeight = null;
                    }
                }
                
                for (var x = 0; x < lines.Length; x++)
                {
                    try
                    {
                        var line = lines[x].Trim();

                        if (string.IsNullOrEmpty(line))
                            continue;

                        if (line[0] == '#')
                            continue;

                        var splits = line.SplitOutsideQuotes(' ', true, true, false);

                        if (curEntryName != null
                            && splits.Length > 1
                            && float.TryParse(splits[0], out var weight))
                        {
                            SaveTable();

                            curItems = new();
                            curEntryWeight = weight;

                            LootItem.ParseItems(splits.Skip(1).ToArray(), curItems);

                            SaveTable();
                        }
                        else if (splits.Length == 1)
                        {
                            SaveTable();

                            curEntryName = splits[0];

                            ApiLog.Debug("LootManager", $"Found entry: {curEntryName}");
                        }
                    }
                    catch (Exception ex)
                    {
                        ApiLog.Error("LootManager", $"Error while parsing line &1{lines[x]}&r:\n{ex}");
                    }
                }
                
                SaveTable();

                Tables = new ReadOnlyDictionary<string, List<LootTable>>(dict);
                
                ApiLog.Info("LootManager", $"Finished parsing loot tables: &1{Tables.Count}&r entries");
            }
        }
    }
}