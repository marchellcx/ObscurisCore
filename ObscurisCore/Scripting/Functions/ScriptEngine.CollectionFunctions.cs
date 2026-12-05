using System.Collections;

namespace ObscurisCore.Scripting;

public partial class ScriptEngine
{
    private void RegisterCollectionFunctions()
    {
        RegisterFunction("random.integer", 2, (context, args) => NextInteger(RequireInt32(args[0], "random.integer"), RequireInt32(args[1], "random.integer")));
        RegisterFunction("random.number", 2, (context, args) => NextNumber(RequireNumber(args[0], "random.number"), RequireNumber(args[1], "random.number")));
        RegisterFunction("random.pick", 1, (context, args) => PickRandom(RequireCollection(args[0], "random.pick")));
        RegisterFunction("random.pickPair", 1, (context, args) => PickPair(RequireDictionary(args[0], "random.pickPair"), "random.pickPair"));
        RegisterFunction("random.weighted", 2, (context, args) => PickWeighted(RequireCollection(args[0], "random.weighted"), RequireCollection(args[1], "random.weighted")));

        RegisterFunction("list.create", 0, (context, args) => new List<object?>());
        RegisterFunction("list.count", 1, (context, args) => (double)RequireCollection(args[0], "list.count").Count);
        RegisterFunction("list.get", 2, (context, args) => GetCollectionItem(RequireCollection(args[0], "list.get"), RequireInteger(args[1], "list.get"), "list.get"));
        RegisterFunction("list.set", 3, (context, args) => SetCollectionItem(RequireCollection(args[0], "list.set"), RequireInteger(args[1], "list.set"), args[2], "list.set"));
        RegisterFunction("list.add", 2, (context, args) => AddCollectionItem(RequireCollection(args[0], "list.add"), args[1]));
        RegisterFunction("list.remove", 2, (context, args) => RemoveCollectionItem(RequireCollection(args[0], "list.remove"), args[1]));
        RegisterFunction("list.removeAt", 2, (context, args) => RemoveCollectionItemAt(RequireCollection(args[0], "list.removeAt"), RequireInteger(args[1], "list.removeAt"), "list.removeAt"));
        RegisterFunction("list.contains", 2, (context, args) => ContainsCollectionItem(RequireCollection(args[0], "list.contains"), args[1]));
        RegisterFunction("list.indexOf", 2, (context, args) => (double)IndexOfCollectionItem(RequireCollection(args[0], "list.indexOf"), args[1]));
        RegisterFunction("list.insert", 3, (context, args) => InsertCollectionItem(RequireCollection(args[0], "list.insert"), RequireInteger(args[1], "list.insert"), args[2]));
        RegisterFunction("list.clear", 1, (context, args) => ClearCollection(RequireCollection(args[0], "list.clear")));

        RegisterFunction("dict.create", 0, (context, args) => new Dictionary<string, object?>(StringComparer.Ordinal));
        RegisterFunction("dict.count", 1, (context, args) => (double)RequireScriptDictionary(RequireDictionary(args[0], "dict.count"), "dict.count").Count);
        RegisterFunction("dict.get", 2, (context, args) => GetDictionaryValue(RequireDictionary(args[0], "dict.get"), RequireString(args[1], "dict.get")));
        RegisterFunction("dict.set", 3, (context, args) => SetDictionaryValue(RequireDictionary(args[0], "dict.set"), RequireString(args[1], "dict.set"), args[2]));
        RegisterFunction("dict.add", 3, (context, args) => AddDictionaryValue(RequireDictionary(args[0], "dict.add"), RequireString(args[1], "dict.add"), args[2]));
        RegisterFunction("dict.remove", 2, (context, args) => RemoveDictionaryValue(RequireDictionary(args[0], "dict.remove"), RequireString(args[1], "dict.remove")));
        RegisterFunction("dict.contains", 2, (context, args) => ContainsDictionaryKey(RequireDictionary(args[0], "dict.contains"), RequireString(args[1], "dict.contains")));
        RegisterFunction("dict.keys", 1, (context, args) => GetDictionaryKeys(RequireDictionary(args[0], "dict.keys")));
        RegisterFunction("dict.values", 1, (context, args) => GetDictionaryValues(RequireDictionary(args[0], "dict.values")));
        RegisterFunction("dict.clear", 1, (context, args) => ClearDictionary(RequireDictionary(args[0], "dict.clear")));

        RegisterFunction("dict.getKey", 1, (context, args) => RequirePair(args[0], "dict.getKey").Key);
        RegisterFunction("dict.getValue", 1, (context, args) => RequirePair(args[0], "dict.getValue").Value);
    }

    private int NextInteger(int minimum, int maximum)
    {
        if (minimum > maximum)
            throw new ScriptRuntimeException("random.integer minimum must not exceed its maximum.");

        var range = (ulong)((long)maximum - minimum + 1);
        var sampleSpace = 1UL << 32;
        var limit = sampleSpace - sampleSpace % range;
        var buffer = new byte[sizeof(uint)];

        uint sample;

        lock (random)
        {
            do
            {
                random.NextBytes(buffer);

                sample = (uint)(buffer[0] | buffer[1] << 8 | buffer[2] << 16 | buffer[3] << 24);
            }
            while ((ulong)sample >= limit);
        }

        return (int)((long)minimum + (long)((ulong)sample % range));
    }

    private double NextNumber(double minimum, double maximum)
    {
        if (minimum > maximum)
            throw new ScriptRuntimeException("random.number minimum must not exceed its maximum.");

        if (minimum == maximum)
            return minimum;

        var range = maximum - minimum;

        if (double.IsInfinity(range))
            throw new ScriptRuntimeException("random.number range is too large.");

        lock (random)
            return minimum + random.NextDouble() * range;
    }

    private static object?[] GetIterationItems(object? value, string functionName)
    {
        if (value is IList list)
        {
            if (list.Count > MaximumCollectionItems)
                throw new ScriptRuntimeException($"{functionName} collection exceeds the {MaximumCollectionItems} item limit.");

            var items = new object?[list.Count];
            list.CopyTo(items, 0);
            return items;
        }

        if (value is IDictionary dictionary)
        {
            if (dictionary.Count > MaximumCollectionItems)
                throw new ScriptRuntimeException($"{functionName} dictionary exceeds the {MaximumCollectionItems} item limit.");

            return RequireScriptDictionary(dictionary, functionName).Keys.Cast<object?>().ToArray();
        }

        throw new ScriptRuntimeException($"{functionName} expects a list or dictionary.");
    }

    private object? PickRandom(IList collection)
    {
        if (collection.Count == 0)
            throw new ScriptRuntimeException("Cannot select a random item from an empty collection.");

        lock (random)
            return collection[random.Next(collection.Count)];
    }

    private object? PickWeighted(IList values, IList weights, string functionName = "random.weighted")
    {
        if (values.Count == 0 || values.Count != weights.Count)
            throw new ScriptRuntimeException($"{functionName} requires equally sized, non-empty value and weight collections.");

        var normalizedWeights = new double[weights.Count];
        var total = 0d;

        for (var i = 0; i < weights.Count; i++)
        {
            var weight = RequireNumber(weights[i], functionName);

            if (weight < 0)
                throw new ScriptRuntimeException($"{functionName} weights cannot be negative.");

            normalizedWeights[i] = weight;

            total += weight;

            if (double.IsInfinity(total))
                throw new ScriptRuntimeException($"{functionName} total weight is too large.");
        }

        if (total <= 0)
            throw new ScriptRuntimeException($"{functionName} requires a positive total weight.");

        double selection;

        lock (random)
            selection = random.NextDouble() * total;

        var lastPositiveWeightIndex = -1;

        for (var i = 0; i < normalizedWeights.Length; i++)
        {
            var weight = normalizedWeights[i];

            if (weight > 0)
                lastPositiveWeightIndex = i;

            selection -= weight;

            if (selection < 0)
                return values[i];
        }

        return values[lastPositiveWeightIndex];
    }

    private static IList RequireCollection(object? value, string functionName)
    {
        if (value is not IList collection)
            throw new ScriptRuntimeException($"{functionName} expects a collection.");

        if (collection.Count > MaximumCollectionItems)
            throw new ScriptRuntimeException($"{functionName} collection exceeds the {MaximumCollectionItems} item limit.");

        return collection;
    }

    private static List<object?> RequireScriptList(IList collection, string functionName)
    {
        if (collection is List<object?> list)
            return list;

        throw new ScriptRuntimeException($"{functionName} can only modify a list created by list.create.");
    }

    private static KeyValuePair<string, object?> RequirePair(object? value, string functionName)
    {
        if (value is KeyValuePair<string, object?> kvp)
            return kvp;

        throw new ScriptRuntimeException($"{functionName} expects a key-value pair.");
    }

    private static IDictionary RequireDictionary(object? value, string functionName)
    {
        if (value is not IDictionary dictionary)
            throw new ScriptRuntimeException($"{functionName} expects a dictionary.");

        if (dictionary.Count > MaximumCollectionItems)
            throw new ScriptRuntimeException($"{functionName} dictionary exceeds the {MaximumCollectionItems} item limit.");

        return dictionary;
    }

    private object? PickPair(IDictionary dictionary, string functionName)
    {
        var keyedDictionary = RequireScriptDictionary(dictionary, functionName);
        var pairs = new List<object?>(keyedDictionary.Count);
        var weights = new List<object?>(keyedDictionary.Count);

        foreach (var pair in keyedDictionary)
        {
            pairs.Add(pair);
            weights.Add(pair.Value);
        }

        return PickWeighted(pairs, weights, functionName);
    }

    private static Dictionary<string, object?> RequireScriptDictionary(IDictionary dictionary, string functionName)
    {
        if (dictionary is Dictionary<string, object?> scriptDictionary)
            return scriptDictionary;

        throw new ScriptRuntimeException($"{functionName} can only modify a dictionary created by dict.create.");
    }

    private static int RequireCollectionIndex(object? value, int count, string functionName, bool allowEnd = false)
    {
        var index = RequireInteger(value, functionName);

        if (index > count || !allowEnd && index == count)
            throw new ScriptRuntimeException($"{functionName} index {index} is outside the collection bounds.");

        return index;
    }

    private static object? GetCollectionItem(IList collection, int index, string functionName)
    {
        index = RequireCollectionIndex(index, collection.Count, functionName);
        return collection[index];
    }

    private static object? SetCollectionItem(IList collection, int index, object? value, string functionName)
    {
        var list = RequireScriptList(collection, functionName);

        index = RequireCollectionIndex(index, list.Count, functionName);

        list[index] = value;
        return value;
    }

    private static double AddCollectionItem(IList collection, object? value)
    {
        var list = RequireScriptList(collection, "list.add");

        if (list.Count >= MaximumCollectionItems)
            throw new ScriptRuntimeException($"list.add cannot exceed the {MaximumCollectionItems} item limit.");

        list.Add(value);
        return list.Count;
    }

    private static bool RemoveCollectionItem(IList collection, object? value)
    {
        var list = RequireScriptList(collection, "list.remove");

        for (var i = 0; i < list.Count; i++)
        {
            if (!ScriptValuesEqual(list[i], value))
                continue;

            list.RemoveAt(i);
            return true;
        }

        return false;
    }

    private static object? RemoveCollectionItemAt(IList collection, int index, string functionName)
    {
        var list = RequireScriptList(collection, functionName);

        index = RequireCollectionIndex(index, list.Count, functionName);

        var value = list[index];

        list.RemoveAt(index);
        return value;
    }

    private static bool ContainsCollectionItem(IList collection, object? value)
    {
        for (var i = 0; i < collection.Count; i++)
            if (ScriptValuesEqual(collection[i], value))
                return true;

        return false;
    }

    private static int IndexOfCollectionItem(IList collection, object? value)
    {
        for (var i = 0; i < collection.Count; i++)
            if (ScriptValuesEqual(collection[i], value))
                return i;

        return -1;
    }

    private static double InsertCollectionItem(IList collection, int index, object? value)
    {
        var list = RequireScriptList(collection, "list.insert");

        index = RequireCollectionIndex(index, list.Count, "list.insert", allowEnd: true);

        if (list.Count >= MaximumCollectionItems)
            throw new ScriptRuntimeException($"list.insert cannot exceed the {MaximumCollectionItems} item limit.");

        list.Insert(index, value);
        return list.Count;
    }

    private static object? ClearCollection(IList collection)
    {
        RequireScriptList(collection, "list.clear").Clear();
        return null;
    }

    private static object? GetDictionaryValue(IDictionary dictionary, string key)
    {
        var scriptDictionary = RequireScriptDictionary(dictionary, "dict.get");
        return scriptDictionary.TryGetValue(key, out var value) ? value : null;
    }

    private static object? SetDictionaryValue(IDictionary dictionary, string key, object? value)
    {
        var scriptDictionary = RequireScriptDictionary(dictionary, "dict.set");

        if (!scriptDictionary.ContainsKey(key) && scriptDictionary.Count >= MaximumCollectionItems)
            throw new ScriptRuntimeException($"dict.set cannot exceed the {MaximumCollectionItems} item limit.");

        scriptDictionary[key] = value;
        return value;
    }

    private static double AddDictionaryValue(IDictionary dictionary, string key, object? value)
    {
        var scriptDictionary = RequireScriptDictionary(dictionary, "dict.add");

        if (scriptDictionary.ContainsKey(key))
            throw new ScriptRuntimeException($"dict.add key '{key}' already exists.");

        if (scriptDictionary.Count >= MaximumCollectionItems)
            throw new ScriptRuntimeException($"dict.add cannot exceed the {MaximumCollectionItems} item limit.");

        scriptDictionary.Add(key, value);
        return scriptDictionary.Count;
    }

    private static bool RemoveDictionaryValue(IDictionary dictionary, string key) =>
        RequireScriptDictionary(dictionary, "dict.remove").Remove(key);

    private static bool ContainsDictionaryKey(IDictionary dictionary, string key) =>
        RequireScriptDictionary(dictionary, "dict.contains").ContainsKey(key);

    private static List<object?> GetDictionaryKeys(IDictionary dictionary) =>
        RequireScriptDictionary(dictionary, "dict.keys").Keys.Cast<object?>().ToList();

    private static List<object?> GetDictionaryValues(IDictionary dictionary) =>
        RequireScriptDictionary(dictionary, "dict.values").Values.ToList();

    private static object? ClearDictionary(IDictionary dictionary)
    {
        RequireScriptDictionary(dictionary, "dict.clear").Clear();
        return null;
    }

    private static object? GetCollectionProperty(object collection, string propertyName) =>
        (collection, propertyName.ToLowerInvariant()) switch
        {
            (IList list, "count") => (double)list.Count,
            (IDictionary dictionary, "count") => (double)RequireScriptDictionary(dictionary, "collection.count").Count,
            (IDictionary dictionary, "keys") => GetDictionaryKeys(dictionary),
            (IDictionary dictionary, "values") => GetDictionaryValues(dictionary),
            _ => throw new ScriptRuntimeException($"Collection has no readable property '{propertyName}'.")
        };
}
