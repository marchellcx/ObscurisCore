namespace ObscurisCore.Scripting.Internal.Expressions;

/// <summary>
/// Represents an expression containing a literal value.
/// </summary>
/// <param name="value">The literal value.</param>
public class LiteralExpression(object? value) : ScriptExpression
{
    /// <summary>
    /// Gets or sets the literal value.
    /// </summary>
    public object? Value = value;
}
