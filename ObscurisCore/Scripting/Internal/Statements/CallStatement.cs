namespace ObscurisCore.Scripting.Internal.Statements;

/// <summary>
/// Represents a script call statement.
/// </summary>
/// <param name="target">The target of the call.</param>
/// <param name="arguments">The expressions used as call arguments.</param>
/// <param name="output">The script variable that receives the call result, or null if the result is not assigned.</param>
public class CallStatement(string target, IReadOnlyList<ScriptExpression> arguments, string? output) : ScriptStatement
{
    /// <summary>
    /// Gets or sets the target.
    /// </summary>
    public string Target = target;

    /// <summary>
    /// Gets or sets the output produced by the call.
    /// </summary>
    public string? Output = output;

    /// <summary>
    /// Gets the script expressions used as arguments.
    /// </summary>
    public IReadOnlyList<ScriptExpression> Arguments = arguments;
}