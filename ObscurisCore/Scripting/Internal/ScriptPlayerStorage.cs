using LabExtended.API;

namespace ObscurisCore.Scripting.Internal;

/// <summary>
/// Stores primitive script values by player user ID for the lifetime of a script engine.
/// </summary>
public sealed class ScriptPlayerStorage
{
    private readonly Dictionary<string, Dictionary<string, object?>> players = new(StringComparer.Ordinal);
    private readonly object sync = new();

    /// <summary>
    /// Gets a value saved for a player.
    /// </summary>
    public bool TryGet(ExPlayer player, string key, out object? value)
    {
        var userId = GetUserId(player);
        ValidateKey(key);

        lock (sync)
        {
            value = null;
            return players.TryGetValue(userId, out var values) && values.TryGetValue(key, out value);
        }
    }

    /// <summary>
    /// Saves a primitive value for a player. Null removes the key.
    /// </summary>
    public void Set(ExPlayer player, string key, object? value)
    {
        var userId = GetUserId(player);
        ValidateKey(key);
        value = NormalizeValue(value);

        lock (sync)
        {
            if (value == null)
            {
                if (players.TryGetValue(userId, out var existing))
                {
                    existing.Remove(key);
                    if (existing.Count == 0)
                        players.Remove(userId);
                }

                return;
            }

            if (!players.TryGetValue(userId, out var values))
                players.Add(userId, values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase));

            values[key] = value;
        }
    }

    /// <summary>
    /// Adds an amount to a player's numeric value, treating a missing value as zero.
    /// </summary>
    public double Increment(ExPlayer player, string key, double amount)
    {
        var userId = GetUserId(player);
        ValidateKey(key);

        lock (sync)
        {
            if (!players.TryGetValue(userId, out var values))
                players.Add(userId, values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase));

            var current = 0d;
            if (values.TryGetValue(key, out var value))
            {
                if (value is not double number)
                    throw new InvalidOperationException($"Player data '{key}' is not numeric.");

                current = number;
            }

            var result = current + amount;
            if (double.IsNaN(result) || double.IsInfinity(result))
                throw new ArgumentOutOfRangeException(nameof(amount), "Player data increments must produce a finite value.");

            values[key] = result;
            return result;
        }
    }

    /// <summary>
    /// Removes a value saved for a player.
    /// </summary>
    public bool Remove(ExPlayer player, string key)
    {
        var userId = GetUserId(player);
        ValidateKey(key);

        lock (sync)
        {
            if (!players.TryGetValue(userId, out var values) || !values.Remove(key))
                return false;

            if (values.Count == 0)
                players.Remove(userId);

            return true;
        }
    }

    /// <summary>
    /// Checks whether a player has a saved value with the specified key.
    /// </summary>
    public bool Contains(ExPlayer player, string key)
    {
        var userId = GetUserId(player);
        ValidateKey(key);

        lock (sync)
            return players.TryGetValue(userId, out var values) && values.ContainsKey(key);
    }

    private static string GetUserId(ExPlayer player)
    {
        if (player == null)
            throw new ArgumentNullException(nameof(player));

        if (string.IsNullOrWhiteSpace(player.UserId))
            throw new InvalidOperationException("Player data requires an ExPlayer with a valid user ID.");

        return player.UserId;
    }

    private static void ValidateKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Player data keys cannot be empty.", nameof(key));
    }

    private static object? NormalizeValue(object? value)
    {
        switch (value)
        {
            case null:
            case string:
            case bool:
                return value;
            case byte number:
                return (double)number;
            case sbyte number:
                return (double)number;
            case short number:
                return (double)number;
            case ushort number:
                return (double)number;
            case int number:
                return (double)number;
            case uint number:
                return (double)number;
            case long number:
                return (double)number;
            case ulong number:
                return (double)number;
            case float number when !float.IsNaN(number) && !float.IsInfinity(number):
                return (double)number;
            case double number when !double.IsNaN(number) && !double.IsInfinity(number):
                return number;
            case decimal number:
                return (double)number;
            default:
                throw new ArgumentException("Player data supports only strings, booleans, finite numbers, and null.", nameof(value));
        }
    }
}
