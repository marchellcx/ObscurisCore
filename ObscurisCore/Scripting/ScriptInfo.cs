using ObscurisCore.Scripting.Internal;

namespace ObscurisCore.Scripting;

/// <summary>
/// Represents a script and its associated name, properties, and functions.
/// </summary>
/// <remarks>Property and function names are matched using ordinal, case-insensitive comparison.</remarks>
public sealed class ScriptInfo
{
    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public string Name = string.Empty;

    /// <summary>
    /// Gets or sets the properties associated with the object.
    /// </summary>
    /// <remarks>Property names are compared using ordinal, case-insensitive matching.</remarks>
    public Dictionary<string, object?> Properties = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the script functions, keyed by name.
    /// </summary>
    /// <remarks>Function names are matched case-insensitively.</remarks>
    public Dictionary<string, ScriptFunction> Functions = new(StringComparer.OrdinalIgnoreCase);
}