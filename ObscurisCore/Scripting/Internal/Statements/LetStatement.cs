namespace ObscurisCore.Scripting.Internal.Statements;

/// <summary>
/// Represents a statement that assigns a script expression to a named variable.
/// </summary>
/// <param name="name">The name of the variable.</param>
/// <param name="value">The script expression assigned to the variable.</param>
public class LetStatement(string name, ScriptExpression value) : ScriptStatement
{
    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public string Name = name;

    /// <summary>
    /// Gets or sets the script expression.
    /// </summary>
    public ScriptExpression Value = value;
}
