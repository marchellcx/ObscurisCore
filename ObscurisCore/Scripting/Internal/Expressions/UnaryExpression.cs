namespace ObscurisCore.Scripting.Internal.Expressions;

/// <summary>
/// Represents a unary operation applied to a script expression.
/// </summary>
/// <param name="operation">The unary operation.</param>
/// <param name="value">The script expression to which the operation is applied.</param>
public class UnaryExpression(string operation, ScriptExpression value) : ScriptExpression
{
    /// <summary>
    /// Gets or sets the operation.
    /// </summary>
    public string Operation = operation;

    /// <summary>
    /// The script expression represented by this operand.
    /// </summary>
    public ScriptExpression Value = value;
}