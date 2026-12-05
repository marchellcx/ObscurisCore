namespace ObscurisCore.Scripting.Internal.Statements;

/// <summary>
/// Represents a return statement in a script.
/// </summary>
/// <param name="value">The script expression to return.</param>
public class ReturnStatement(ScriptExpression? value) : ScriptStatement
{
    /// <summary>
    /// Gets or sets the script expression returned by the statement.
    /// </summary>
    public ScriptExpression? Value = value;
}
