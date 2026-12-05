namespace ObscurisCore.Scripting.Internal;

/// <summary>
/// Represents a named function containing parameters and executable statements.
/// </summary>
public class ScriptFunction
{
    /// <summary>
    /// The name.
    /// </summary>
    public string Name = string.Empty;

    /// <summary>
    /// Gets or sets the parameters.
    /// </summary>
    public string[] Parameters = [];

    /// <summary>
    /// The statements that comprise the function body.
    /// </summary>
    public required IReadOnlyList<ScriptStatement> Body;
}