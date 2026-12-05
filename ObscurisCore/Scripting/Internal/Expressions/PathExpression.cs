namespace ObscurisCore.Scripting.Internal.Expressions;   

/// <summary>
/// Represents a script expression that identifies a member of a root object.
/// </summary>
/// <param name="root">The name of the root object.</param>
/// <param name="member">The name of the member.</param>
public class PathExpression(string root, string member) : ScriptExpression
{
    /// <summary>
    /// Gets or sets the root path.
    /// </summary>
    public string Root = root;

    /// <summary>
    /// Gets or sets the member.
    /// </summary>
    public string Member = member;
}
