namespace ObscurisCore.Scripting.Internal.Expressions;

/// <summary>
/// Represents a string containing literal text and expressions evaluated during script execution.
/// </summary>
/// <param name="parts">The literal and expression parts of the string, in order.</param>
public class InterpolatedStringExpression(IReadOnlyList<ScriptExpression> parts) : ScriptExpression
{
    /// <summary>
    /// Gets the ordered literal and expression parts of the string.
    /// </summary>
    public IReadOnlyList<ScriptExpression> Parts = parts;
}
