namespace ObscurisCore.Scripting.Internal.Expressions;

/// <summary>
/// Represents an expression that refers to a script name.
/// </summary>
/// <param name="name">The name associated with the expression.</param>
public class NameExpression(string name) : ScriptExpression
{
    /// <summary>
    /// The name associated with the expression.
    /// </summary>
    public string Name = name;
}
