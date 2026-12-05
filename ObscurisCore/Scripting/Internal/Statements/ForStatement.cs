namespace ObscurisCore.Scripting.Internal.Statements;

/// <summary>
/// Represents a for statement that iterates over a snapshot of a collection.
/// </summary>
/// <param name="variable">The local variable assigned each collection item.</param>
/// <param name="collection">The expression that evaluates to an iterable collection.</param>
/// <param name="body">The statements executed for each item.</param>
public class ForStatement(string variable, ScriptExpression collection, IReadOnlyList<ScriptStatement> body) : ScriptStatement
{
    /// <summary>
    /// Gets the iteration variable name.
    /// </summary>
    public string Variable = variable;

    /// <summary>
    /// Gets the collection expression.
    /// </summary>
    public ScriptExpression Collection = collection;

    /// <summary>
    /// Gets the statements executed for each item.
    /// </summary>
    public IReadOnlyList<ScriptStatement> Body = body;
}
