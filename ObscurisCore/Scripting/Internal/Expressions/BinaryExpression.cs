namespace ObscurisCore.Scripting.Internal.Expressions;

/// <summary>
/// Represents a binary script expression.
/// </summary>
/// <param name="operation">The operation performed by the expression.</param>
/// <param name="left">The left-hand script expression.</param>
/// <param name="right">The right-hand script expression.</param>
public class BinaryExpression(string operation, ScriptExpression left, ScriptExpression right) : ScriptExpression
{
    /// <summary>
    /// Gets or sets the operation.
    /// </summary>
    public string Operation = operation;

    /// <summary>
    /// Gets or sets the left-hand script expression.
    /// </summary>
    public ScriptExpression Left = left;

    /// <summary>
    /// Gets or sets the expression on the right side of the binary expression.
    /// </summary>
    public ScriptExpression Right = right;
}