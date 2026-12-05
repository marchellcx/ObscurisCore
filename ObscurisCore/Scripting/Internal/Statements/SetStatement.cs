namespace ObscurisCore.Scripting.Internal.Statements;   

/// <summary>
/// Represents a statement that assigns a script expression to a target.
/// </summary>
/// <param name="target">The target receiving the assigned value.</param>
/// <param name="value">The script expression assigned to the target.</param>
public class SetStatement(string target, ScriptExpression value) : ScriptStatement
{
    /// <summary>
    /// Gets or sets the target string.
    /// </summary>
    public string Target = target;

    /// <summary>
    /// Gets or sets the script expression assigned to this statement.
    /// </summary>
    public ScriptExpression Value = value;
}