namespace ObscurisCore.Scripting.Internal.Statements;

/// <summary>
/// Represents a conditional script statement.
/// </summary>
/// <param name="condition">The expression that determines which statements execute.</param>
/// <param name="whenTrue">The statements to execute when the condition is true.</param>
/// <param name="whenFalse">The statements to execute when the condition is false.</param>
public class IfStatement(ScriptExpression condition, IReadOnlyList<ScriptStatement> whenTrue, IReadOnlyList<ScriptStatement> whenFalse) : ScriptStatement
{
    /// <summary>
    /// The expression evaluated to determine whether the statement executes.
    /// </summary>
    public ScriptExpression Condition = condition;

    /// <summary>
    /// Statements executed when the condition is true.
    /// </summary>
    public IReadOnlyList<ScriptStatement> WhenTrue = whenTrue;

    /// <summary>
    /// Gets the statements to execute when the condition is false.
    /// </summary>
    public IReadOnlyList<ScriptStatement> WhenFalse = whenFalse;
}
