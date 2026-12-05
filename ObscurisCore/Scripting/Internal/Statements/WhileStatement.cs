namespace ObscurisCore.Scripting.Internal.Statements;

/// <summary>
/// Represents a while statement that repeatedly executes a body while a condition is satisfied.
/// </summary>
/// <param name="condition">The expression that determines whether the body is executed.</param>
/// <param name="body">The statements to execute while the condition is satisfied.</param>
public class WhileStatement(ScriptExpression condition, IReadOnlyList<ScriptStatement> body) : ScriptStatement
{
    /// <summary>
    /// Gets or sets the expression that determines whether the script continues executing.
    /// </summary>
    public ScriptExpression Condition = condition;

    /// <summary>
    /// Gets the statements in the body.
    /// </summary>
    public IReadOnlyList<ScriptStatement> Body = body;
}