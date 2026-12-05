using System.Collections.ObjectModel;

using LabExtended.API;

namespace ObscurisCore.Scripting;

/// <summary>
/// Carries player data and values shared by every script in one execution run.
/// </summary>
public class ScriptContext
{
    private readonly Dictionary<string, object?> outputs = new(StringComparer.OrdinalIgnoreCase);
    private readonly ReadOnlyDictionary<string, object?> readOnlyOutputs;

    /// <summary>
    /// Creates a script context for a single execution run.
    /// </summary>
    /// <param name="player">The optional player associated with this run.</param>
    public ScriptContext(ExPlayer? player = null)
    {
        Player = player;
        readOnlyOutputs = new ReadOnlyDictionary<string, object?>(outputs);
    }

    /// <summary>
    /// Gets the player associated with this run, if any.
    /// </summary>
    public ExPlayer? Player { get; }

    /// <summary>
    /// Gets the outputs currently shared by scripts in this run.
    /// </summary>
    public IReadOnlyDictionary<string, object?> Outputs => readOnlyOutputs;

    /// <summary>
    /// Gets a shared output value.
    /// </summary>
    public bool TryGetOutput(string name, out object? value) 
        => outputs.TryGetValue(name, out value);

    /// <summary>
    /// Sets a shared output value.
    /// </summary>
    public void SetOutput(string name, object? value)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Output names cannot be empty.", nameof(name));

        outputs[name] = value;
    }
}
