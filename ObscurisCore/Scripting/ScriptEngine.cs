using ObscurisCore.Scripting.Internal;
using ObscurisCore.Scripting.Internal.Statements;
using ObscurisCore.Scripting.Internal.Expressions;

using System.Collections;
using System.Globalization;

using LabExtended.API;

using MEC;

using LabExtended.Core;
using LabExtended.Events;

namespace ObscurisCore.Scripting;

/// <summary>
/// Parses, validates, stores, and executes restricted scripts using explicitly registered host functions.
/// </summary>
public partial class ScriptEngine
{
    public ScriptEngine()
    {
        ExRoundEvents.WaitingForPlayers += OnWaiting;
    }

    /// <summary>
    /// Reports script execution errors.
    /// </summary>
    public class ScriptRuntimeException(string message) : Exception(message);

    /// <summary>
    /// Represents a named scripting host function and its callback.
    /// </summary>
    /// <param name="name">The name of the host function.</param>
    /// <param name="argumentCount">The number of arguments accepted by the host function, or null when the count is unspecified.</param>
    /// <param name="callback">The callback invoked when the host function executes.</param>
    public class HostFunction(string name, int? argumentCount, Func<ScriptContext, IReadOnlyList<object?>, object?> callback)
    {
        /// <summary>
        /// Gets or sets the name.
        /// </summary>
        public string Name = name;

        /// <summary>
        /// Gets or sets the number of arguments.
        /// </summary>
        public int? ArgumentCount = argumentCount;

        /// <summary>
        /// Handles callback invocation for a scripting operation.
        /// </summary>
        public Func<ScriptContext, IReadOnlyList<object?>, object?> Callback = callback;
    }

    /// <summary>
    /// Represents the state of a script during execution.
    /// </summary>
    /// <param name="context">The script context used for execution.</param>
    public class RunState(ScriptContext context)
    {
        /// <summary>
        /// The script context used for script execution.
        /// </summary>
        public ScriptContext Context = context;

        /// <summary>
        /// Variables available to the script execution context.
        /// </summary>
        /// <remarks>Keys are matched without regard to case.</remarks>
        public Dictionary<string, object?> Locals = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// The depth of the item.
        /// </summary>
        public int Depth;

        /// <summary>
        /// Gets or sets the number of statements.
        /// </summary>
        public int StatementCount;

        /// <summary>
        /// Gets or sets the number of statements executed since the last frame yield.
        /// </summary>
        public int StatementsSinceYield;

        /// <summary>
        /// Indicates whether the current function has returned.
        /// </summary>
        public bool ReturnRequested;

        /// <summary>
        /// Gets or sets the current function's return value.
        /// </summary>
        public object? ReturnValue;
    }

    /// <summary>
    /// Represents a script return signal and carries the associated value.
    /// </summary>
    /// <param name="value">The value returned by the script operation.</param>
    public class ReturnSignal(object? value) : Exception
    {
        /// <summary>
        /// The value associated with this script operation.
        /// </summary>
        public object? Value = value;
    }

    /// <summary>
    /// The maximum allowed call depth.
    /// </summary>
    public const int MaximumCallDepth = 32;

    /// <summary>
    /// The maximum number of statements allowed in a script run.
    /// </summary>
    /// <remarks>Execution stops when this limit is exceeded.</remarks>
    public const int MaximumStatementsPerRun = 10000;

    /// <summary>
    /// The maximum number of statements processed before a script yields for one frame.
    /// </summary>
    public const int StatementsPerFrame = 100;

    /// <summary>
    /// The maximum number of items supported by a script collection.
    /// </summary>
    public const int MaximumCollectionItems = 10000;

    private readonly Random random = new();
    private IReadOnlyList<string>? validationErrors;

    public readonly Dictionary<string, ScriptInfo> Scripts = new(StringComparer.OrdinalIgnoreCase);

    public readonly Dictionary<string, HostFunction> HostFunctions = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the in-memory player data store used by standard functions.
    /// </summary>
    public ScriptPlayerStorage PlayerStorage { get; } = new();

    /// <summary>
    /// Gets the names of all scripts currently loaded in memory.
    /// </summary>
    public IReadOnlyCollection<string> ScriptNames => Scripts.Keys.ToArray();

    /// <summary>
    /// Registers a host function with the script engine.
    /// </summary>
    /// <param name="name">The non-empty dotted name of the function.</param>
    /// <param name="argumentCount">The expected argument count, or null when the callback accepts an arbitrary argument count.</param>
    /// <param name="callback">The callback invoked for the host function.</param>
    /// <exception cref="ArgumentException">Thrown when name is empty or contains an empty segment.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when argumentCount is negative.</exception>
    /// <exception cref="ArgumentNullException">Thrown when callback is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when name is already registered.</exception>
    public void RegisterFunction(string name, int? argumentCount, Func<ScriptContext, IReadOnlyList<object?>, object?> callback)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Split('.').Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("A function name must be a non-empty dotted name.", nameof(name));

        if (argumentCount < 0)
            throw new ArgumentOutOfRangeException(nameof(argumentCount));

        if (callback == null)
            throw new ArgumentNullException(nameof(callback));

        if (HostFunctions.ContainsKey(name))
            throw new InvalidOperationException($"Host function '{name}' is already registered.");

        HostFunctions.Add(name, new HostFunction(name, argumentCount, callback));

        ApiLog.Info("ScriptEngine", $"Registered function &3{name}&r");

        validationErrors = null;
    }

    /// <summary>
    /// Loads and registers a script from source code.
    /// </summary>
    /// <param name="source">The source code of the script to parse and load.</param>
    /// <exception cref="InvalidOperationException">A script with the same name is already loaded.</exception>
    public void Load(string source)
    {
        ApiLog.Info("ScriptEngine", $"Loading script from source ..");

        var info = ScriptParser.Parse(source);

        if (Scripts.ContainsKey(info.Name))
            throw new InvalidOperationException($"Script '{info.Name}' is already loaded.");

        Scripts.Add(info.Name, info);

        ApiLog.Info("ScriptEngine", $"Loaded script &3{info.Name}&r!");

        validationErrors = null;
    }

    /// <summary>
    /// Loads and parses one .script text file.
    /// </summary>
    public void LoadFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) 
            throw new ArgumentException("A file path is required.", nameof(path));

        var name = Path.GetFileName(path);

        ApiLog.Info("ScriptEngine", $"Loading script &3{name}&r ..");

        Load(File.ReadAllText(path));
    }

    /// <summary>
    /// Attempts to retrieve a property value from the specified script.
    /// </summary>
    /// <param name="scriptName">The name of the script that contains the property.</param>
    /// <param name="propertyName">The name of the property to retrieve.</param>
    /// <param name="value">When this method returns, contains the property value if found; otherwise, null.</param>
    /// <returns>true if both the script and property are found; otherwise, false.</returns>
    public bool TryGetProperty(string scriptName, string propertyName, out object? value)
    {
        value = null;
        return Scripts.TryGetValue(scriptName, out var script) && script.Properties.TryGetValue(propertyName, out value);
    }

    /// <summary>
    /// Sets the value of a property on a loaded script.
    /// </summary>
    /// <param name="scriptName">The name of the script.</param>
    /// <param name="propertyName">The name of the property.</param>
    /// <param name="value">The value to assign to the property.</param>
    /// <exception cref="KeyNotFoundException">Thrown when the script is not loaded or the property is not defined.</exception>
    public void SetProperty(string scriptName, string propertyName, object? value)
    {
        if (!Scripts.TryGetValue(scriptName, out var script))
            throw new KeyNotFoundException($"Script '{scriptName}' is not loaded.");

        if (!script.Properties.ContainsKey(propertyName))
            throw new KeyNotFoundException($"Script '{scriptName}' has no property '{propertyName}'.");

        script.Properties[propertyName] = value;

        ApiLog.Info("ScriptEngine", $"Changed property &3{propertyName}&r of script &1{scriptName}&r");
    }

    /// <summary>
    /// Loads every .script file in a directory. Parsing is atomic: no scripts are added if any file fails to parse.
    /// </summary>
    public void LoadDirectory(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
            throw new ArgumentException("A directory is required.", nameof(directory));

        if (!Directory.Exists(directory))
            throw new DirectoryNotFoundException($"Script directory '{directory}' does not exist.");

        var parsed = Directory.GetFiles(directory, "*.script", SearchOption.TopDirectoryOnly)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .Select(path => (Path: path, Script: ScriptParser.Parse(File.ReadAllText(path))))
            .ToList();

        var names = new HashSet<string>(Scripts.Keys, StringComparer.OrdinalIgnoreCase);

        foreach (var item in parsed)
            if (!names.Add(item.Script.Name))
                throw new InvalidOperationException($"Script '{item.Script.Name}' in '{item.Path}' duplicates a loaded or selected script.");

        foreach (var item in parsed)
        {
            Scripts.Add(item.Script.Name, item.Script);

            ApiLog.Info("ScriptEngine", $"Loaded script &3{item.Script.Name}&r!");
        }

        if (parsed.Count > 0)
            validationErrors = null;
    }

    /// <summary>
    /// Checks that all cross-script properties, script functions, and host functions resolve.
    /// </summary>
    public IReadOnlyList<string> Validate()
    {
        if (validationErrors != null)
            return validationErrors;

        var errors = new List<string>();

        foreach (var script in Scripts.Values)
            foreach (var function in script.Functions.Values)
                ValidateStatements(script, function, function.Body, errors, new HashSet<string>(function.Parameters, StringComparer.OrdinalIgnoreCase));

        validationErrors = errors.AsReadOnly();
        return validationErrors;
    }

    /// <summary>
    /// Starts a script function as a MEC coroutine on Unity's main thread.
    /// </summary>
    /// <param name="scriptName">The name of the script containing the function.</param>
    /// <param name="functionName">The name of the function to execute.</param>
    /// <param name="context">The execution context for the script.</param>
    /// <param name="onCompleted">Called with the function's return value when execution completes.</param>
    /// <param name="onError">Called if script execution fails.</param>
    /// <param name="arguments">The arguments passed to the function.</param>
    /// <returns>A handle for the running MEC coroutine.</returns>
    /// <remarks>Execution yields after <see cref="StatementsPerFrame"/> statements. Host callbacks still run synchronously and should remain short.</remarks>
    public CoroutineHandle Execute(string scriptName, string functionName, ScriptContext context, Action<object?>? onCompleted, Action<Exception>? onError, params object?[] arguments)
    {
        if (context == null)
            throw new ArgumentNullException(nameof(context));

        if (arguments == null)
            throw new ArgumentNullException(nameof(arguments));

        var errors = Validate();

        if (errors.Count > 0)
            throw new ScriptRuntimeException("Scripts are invalid: " + string.Join("; ", errors));

        if (!Scripts.TryGetValue(scriptName, out var script))
            throw new ScriptRuntimeException($"Script '{scriptName}' is not loaded.");

        if (!script.Functions.TryGetValue(functionName, out var function))
            throw new ScriptRuntimeException($"Function '{functionName}' does not exist in script '{scriptName}'.");

        if (arguments.Length != function.Parameters.Length)
            throw new ScriptRuntimeException($"'{script.Name}.{function.Name}' expects {function.Parameters.Length} argument(s), got {arguments.Length}.");

        return Timing.RunCoroutine(ExecuteCoroutine(script, function, context, arguments, onCompleted, onError));
    }

    /// <summary>
    /// Executes a script function and starts its coroutine.
    /// </summary>
    /// <param name="script">The script containing the function.</param>
    /// <param name="function">The script function to execute.</param>
    /// <param name="context">The context in which the function executes.</param>
    /// <param name="onCompleted">The callback invoked with the function result when execution completes.</param>
    /// <param name="onError">The callback invoked if execution raises an exception.</param>
    /// <param name="arguments">The arguments passed to the function.</param>
    /// <returns>A handle for the started coroutine.</returns>
    /// <exception cref="ArgumentNullException">Thrown when script, function, context, onCompleted, onError, or arguments is null.</exception>
    /// <exception cref="ScriptRuntimeException">Thrown when script validation fails or the argument count does not match the function parameters.</exception>
    public CoroutineHandle Execute(ScriptInfo script, ScriptFunction function, ScriptContext context, Action<object?>? onCompleted, Action<Exception>? onError, params object?[] arguments)
    {
        if (script == null)
            throw new ArgumentNullException(nameof(script));

        if (function == null)
            throw new ArgumentNullException(nameof(function));

        if (context == null)
            throw new ArgumentNullException(nameof(context));

        if (arguments == null)
            throw new ArgumentNullException(nameof(arguments));

        var errors = Validate();

        if (errors.Count > 0)
            throw new ScriptRuntimeException("Scripts are invalid: " + string.Join("; ", errors));

        if (arguments.Length != function.Parameters.Length)
            throw new ScriptRuntimeException($"'{script.Name}.{function.Name}' expects {function.Parameters.Length} argument(s), got {arguments.Length}.");

        return Timing.RunCoroutine(ExecuteCoroutine(script, function, context, arguments, onCompleted, onError));
    }

    private IEnumerator<float> ExecuteCoroutine(ScriptInfo script, ScriptFunction function, ScriptContext context, IReadOnlyList<object?> arguments, Action<object?> onCompleted, Action<Exception> onError)
    {
        var state = new RunState(context);
        var result = new ExecutionResult();
        var time = DateTime.UtcNow;

        ApiLog.Info("ScriptEngine", $"Executing script &3{script.Name}&r (function &6{function.Name}&r)");

        using (var execution = InvokeCoroutine(script, function, arguments, state, value => result.Value = value))
        {
            while (true)
            {
                yield return Timing.WaitForOneFrame;

                var hasNext = false;
                var waitTime = 0f;

                try
                {
                    hasNext = execution.MoveNext();

                    if (!hasNext)
                        break;

                    waitTime = execution.Current;
                }
                catch (Exception exception)
                {
                    ApiLog.Error("ScriptEngine", exception);

                    onError(exception);
                    yield break;
                }

                if (waitTime != 0f)
                    yield return waitTime;
            }
        }

        var duration = DateTime.UtcNow - time;

        ApiLog.Info("ScriptEngine", $"Finished executing script &3{script.Name}&r (function &6{function.Name}&r) in &1{duration.TotalSeconds}&rs!");

        try
        {
            onCompleted?.Invoke(result.Value);
        }
        catch (Exception exception)
        {
            onError?.Invoke(exception);

            ApiLog.Error("ScriptEngine", exception);
        }
    }

    private sealed class ExecutionResult
    {
        public object? Value;
    }

    private void ValidateStatements(ScriptInfo owner, ScriptFunction function, IReadOnlyList<ScriptStatement> statements, List<string> errors, HashSet<string> locals)
    {
        foreach (var statement in statements)
        {
            switch (statement)
            {
                case LetStatement let:
                    ValidateExpression(owner, function, let.Value, errors, locals);
                    locals.Add(let.Name);
                    break;

                case SetStatement set:
                    ValidatePath(owner, set.Target, false, errors, locals);
                    ValidateExpression(owner, function, set.Value, errors, locals);
                    break;

                case CallStatement call:
                    var lastDot = call.Target.LastIndexOf('.');

                    if (lastDot <= 0 || lastDot == call.Target.Length - 1)
                    {
                        errors.Add($"{owner.Name}.{function.Name}: call target '{call.Target}' must be a dotted function name.");
                        break;
                    }

                    var scope = call.Target.Substring(0, lastDot);
                    var method = call.Target.Substring(lastDot + 1);

                    if (scope.Equals("self", StringComparison.OrdinalIgnoreCase) || scope.Equals(owner.Name, StringComparison.OrdinalIgnoreCase))
                        ValidateScriptCall(owner, owner, method, call.Arguments.Count, function, errors);
                    else if (Scripts.TryGetValue(scope, out var targetScript))
                        ValidateScriptCall(owner, targetScript, method, call.Arguments.Count, function, errors);
                    else if (!HostFunctions.TryGetValue(call.Target, out var host))
                        errors.Add($"{owner.Name}.{function.Name}: function '{call.Target}' is not registered.");
                    else if (host.ArgumentCount.HasValue && host.ArgumentCount.Value != call.Arguments.Count)
                        errors.Add($"{owner.Name}.{function.Name}: '{call.Target}' expects {host.ArgumentCount.Value} argument(s), got {call.Arguments.Count}.");

                    foreach (var argument in call.Arguments) 
                        ValidateExpression(owner, function, argument, errors, locals);

                    if (call.Output != null)
                        ValidatePath(owner, call.Output, false, errors, locals);

                    break;

                case ReturnStatement result:
                    if (result.Value != null)
                        ValidateExpression(owner, function, result.Value, errors, locals);
                    break;

                case IfStatement conditional:
                    ValidateExpression(owner, function, conditional.Condition, errors, locals);
                    ValidateStatements(owner, function, conditional.WhenTrue, errors, locals);
                    ValidateStatements(owner, function, conditional.WhenFalse, errors, locals);
                    break;

                case WhileStatement loop:
                    ValidateExpression(owner, function, loop.Condition, errors, locals);
                    ValidateStatements(owner, function, loop.Body, errors, locals);
                    break;

                case ForStatement loop:
                    ValidateExpression(owner, function, loop.Collection, errors, locals);
                    var loopLocals = new HashSet<string>(locals, StringComparer.OrdinalIgnoreCase)
                    {
                        loop.Variable
                    };
                    ValidateStatements(owner, function, loop.Body, errors, loopLocals);
                    break;
            }
        }
    }

    private void ValidateScriptCall(ScriptInfo owner, ScriptInfo target, string functionName, int argumentCount, ScriptFunction caller, List<string> errors)
    {
        if (!target.Functions.TryGetValue(functionName, out var function))
            errors.Add($"{owner.Name}.{caller.Name}: script '{target.Name}' has no function '{functionName}'.");
        else if (function.Parameters.Length != argumentCount)
            errors.Add($"{owner.Name}.{caller.Name}: '{target.Name}.{functionName}' expects {function.Parameters.Length} argument(s), got {argumentCount}.");
    }

    private void ValidateExpression(ScriptInfo owner, ScriptFunction function, ScriptExpression expression, List<string> errors, HashSet<string> locals)
    {
        switch (expression)
        {
            case NameExpression name when name.Name.Equals("players", StringComparison.OrdinalIgnoreCase):
                break;

            case PathExpression path:
                ValidatePath(owner, path.Root + "." + path.Member, true, errors, locals);
                break;

            case InterpolatedStringExpression interpolated:
                foreach (var part in interpolated.Parts)
                    ValidateExpression(owner, function, part, errors, locals);
                break;

            case UnaryExpression unary:
                ValidateExpression(owner, function, unary.Value, errors, locals);
                break;

            case BinaryExpression binary:
                ValidateExpression(owner, function, binary.Left, errors, locals);
                ValidateExpression(owner, function, binary.Right, errors, locals);
                break;
        }
    }

    private void ValidatePath(ScriptInfo owner, string path, bool reading, List<string> errors, HashSet<string> locals)
    {
        var parts = path.Split('.');

        if (parts.Length != 2)
        {
            errors.Add($"{owner.Name}: '{path}' must be context.<key>, self.<property>, or <script>.<property>.");
            return;
        }

        if (parts[0].Equals("context", StringComparison.OrdinalIgnoreCase))
            return;

        if (locals.Contains(parts[0]))
        {
            if (!IsPlayerProperty(parts[1]))
                errors.Add($"{owner.Name}: local '{parts[0]}' has no readable ExPlayer property '{parts[1]}'.");

            return;
        }

        if (parts[0].Equals("player", StringComparison.OrdinalIgnoreCase))
        {
            if (!reading)
            {
                errors.Add($"{owner.Name}: player properties are read-only.");
                return;
            }

            if (!IsPlayerProperty(parts[1]))
                errors.Add($"{owner.Name}: player has no readable property '{parts[1]}'.");

            return;
        }

        if (parts[0].Equals("players", StringComparison.OrdinalIgnoreCase))
        {
            if (!reading || !parts[1].Equals("count", StringComparison.OrdinalIgnoreCase))
                errors.Add($"{owner.Name}: 'players.count' is the only readable player-list property.");

            return;
        }

        ScriptInfo? target = null;

        if (parts[0].Equals("self", StringComparison.OrdinalIgnoreCase))
            target = owner;
        else
            Scripts.TryGetValue(parts[0], out target);

        if (target == null)
        {
            errors.Add($"{owner.Name}: script '{parts[0]}' is not loaded.");
            return;
        }

        if (!target.Properties.ContainsKey(parts[1]))
            errors.Add($"{owner.Name}: script '{target.Name}' has no property '{parts[1]}'.");
    }

    private IEnumerator<float> InvokeCoroutine(ScriptInfo program, ScriptFunction function, IReadOnlyList<object?> arguments, RunState state, Action<object?> onCompleted)
    {
        if (state.Depth >= MaximumCallDepth)
            throw new ScriptRuntimeException($"Maximum script call depth ({MaximumCallDepth}) exceeded.");

        var previousLocals = state.Locals;
        var previousReturnRequested = state.ReturnRequested;
        var previousReturnValue = state.ReturnValue;
        var locals = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < arguments.Count; i++)
            locals.Add(function.Parameters[i], arguments[i]);

        state.Locals = locals;
        state.ReturnRequested = false;
        state.ReturnValue = null;
        state.Depth++;

        try
        {
            using (var statements = ExecuteStatementsCoroutine(program, function.Body, state))
                while (statements.MoveNext())
                    yield return statements.Current;

            onCompleted(state.ReturnValue);
        }
        finally
        {
            state.Depth--;
            state.Locals = previousLocals;
            state.ReturnRequested = previousReturnRequested;
            state.ReturnValue = previousReturnValue;
        }
    }

    private IEnumerator<float> ExecuteStatementsCoroutine(ScriptInfo program, IReadOnlyList<ScriptStatement> statements, RunState state)
    {
        foreach (var statement in statements)
        {
            if (state.ReturnRequested)
                yield break;

            if (++state.StatementCount > MaximumStatementsPerRun)
                throw new ScriptRuntimeException($"Maximum statement count ({MaximumStatementsPerRun}) exceeded.");

            if (++state.StatementsSinceYield >= StatementsPerFrame)
            {
                state.StatementsSinceYield = 0;
                yield return 0f;
            }

            switch (statement)
            {
                case LetStatement let:
                    state.Locals[let.Name] = Evaluate(program, let.Value, state);
                    break;

                case SetStatement set:
                    SetPath(program, set.Target, Evaluate(program, set.Value, state), state);
                    break;

                case CallStatement call:
                    var values = call.Arguments.Select(x => Evaluate(program, x, state)).ToArray();
                    var callResult = new ExecutionResult();

                    using (var callRoutine = CallCoroutine(program, call.Target, values, state, value => callResult.Value = value))
                        while (callRoutine.MoveNext())
                            yield return callRoutine.Current;

                    if (call.Output != null)
                        SetPath(program, call.Output, callResult.Value, state);

                    break;

                case ReturnStatement result:
                    state.ReturnValue = result.Value == null ? null : Evaluate(program, result.Value, state);
                    state.ReturnRequested = true;
                    break;

                case IfStatement conditional:
                    using (var branch = ExecuteStatementsCoroutine(program, IsTruthy(Evaluate(program, conditional.Condition, state)) ? conditional.WhenTrue : conditional.WhenFalse, state))
                        while (branch.MoveNext())
                            yield return branch.Current;

                    break;

                case WhileStatement loop:
                    while (!state.ReturnRequested && IsTruthy(Evaluate(program, loop.Condition, state)))
                    {
                        if (++state.StatementCount > MaximumStatementsPerRun)
                            throw new ScriptRuntimeException($"Maximum statement count ({MaximumStatementsPerRun}) exceeded.");

                        if (++state.StatementsSinceYield >= StatementsPerFrame)
                        {
                            state.StatementsSinceYield = 0;
                            yield return 0f;
                        }

                        using (var body = ExecuteStatementsCoroutine(program, loop.Body, state))
                            while (body.MoveNext())
                                yield return body.Current;
                    }
                    break;

                case ForStatement loop:
                    var items = GetIterationItems(Evaluate(program, loop.Collection, state), "for statement");
                    var hadPreviousValue = state.Locals.TryGetValue(loop.Variable, out var previousValue);

                    try
                    {
                        for (var itemIndex = 0; itemIndex < items.Length && !state.ReturnRequested; itemIndex++)
                        {
                            if (++state.StatementCount > MaximumStatementsPerRun)
                                throw new ScriptRuntimeException($"Maximum statement count ({MaximumStatementsPerRun}) exceeded.");

                            if (++state.StatementsSinceYield >= StatementsPerFrame)
                            {
                                state.StatementsSinceYield = 0;
                                yield return 0f;
                            }

                            state.Locals[loop.Variable] = items[itemIndex];

                            using (var body = ExecuteStatementsCoroutine(program, loop.Body, state))
                                while (body.MoveNext())
                                    yield return body.Current;
                        }
                    }
                    finally
                    {
                        if (hadPreviousValue)
                            state.Locals[loop.Variable] = previousValue;
                        else
                            state.Locals.Remove(loop.Variable);
                    }
                    break;
            }
        }
    }

    private IEnumerator<float> CallCoroutine(ScriptInfo current, string target, IReadOnlyList<object?> arguments, RunState state, Action<object?> onCompleted)
    {
        var lastDot = target.LastIndexOf('.');
        var scope = target.Substring(0, lastDot);
        var method = target.Substring(lastDot + 1);

        if (scope.Equals("self", StringComparison.OrdinalIgnoreCase) || scope.Equals(current.Name, StringComparison.OrdinalIgnoreCase))
        {
            using (var call = InvokeCoroutine(current, current.Functions[method], arguments, state, onCompleted))
                while (call.MoveNext())
                    yield return call.Current;

            yield break;
        }

        if (Scripts.TryGetValue(scope, out var script))
        {
            using (var call = InvokeCoroutine(script, script.Functions[method], arguments, state, onCompleted))
                while (call.MoveNext())
                    yield return call.Current;

            yield break;
        }

        var host = HostFunctions[target];

        if (host.ArgumentCount.HasValue && host.ArgumentCount.Value != arguments.Count)
            throw new ScriptRuntimeException($"'{target}' expects {host.ArgumentCount.Value} argument(s), got {arguments.Count}.");

        onCompleted(host.Callback(state.Context, arguments));
    }

    private object? Evaluate(ScriptInfo current, ScriptExpression expression, RunState state)
    {
        switch (expression)
        {
            case LiteralExpression literal: 
                return literal.Value;

            case InterpolatedStringExpression interpolated:
                var builder = new System.Text.StringBuilder();

                foreach (var part in interpolated.Parts)
                    builder.Append(ToScriptString(Evaluate(current, part, state)));

                return builder.ToString();

            case NameExpression name:
                if (state.Locals.TryGetValue(name.Name, out var value))
                    return value;

                if (name.Name.Equals("player", StringComparison.OrdinalIgnoreCase))
                    return state.Context.Player;

                if (name.Name.Equals("players", StringComparison.OrdinalIgnoreCase))
                    return ExPlayer.Players.ToList();

                throw new ScriptRuntimeException($"Unknown value '{name.Name}'.");

            case PathExpression path:
                if (path.Root.Equals("context", StringComparison.OrdinalIgnoreCase))
                    return state.Context.TryGetOutput(path.Member, out var output) ? output : null;

                if (state.Locals.TryGetValue(path.Root, out var localValue))
                {
                    if (localValue is ExPlayer localPlayer)
                        return GetPlayerProperty(localPlayer, path.Member);

                    if (localValue is IList or IDictionary)
                        return GetCollectionProperty(localValue, path.Member);

                    throw new ScriptRuntimeException($"Local '{path.Root}' has no readable properties.");
                }

                if (path.Root.Equals("player", StringComparison.OrdinalIgnoreCase))
                    return GetPlayerProperty(state.Context.Player, path.Member);

                if (path.Root.Equals("players", StringComparison.OrdinalIgnoreCase))
                    return (double)ExPlayer.Count;

                var target = path.Root.Equals("self", StringComparison.OrdinalIgnoreCase) ? current : Scripts[path.Root];
                return target.Properties[path.Member];

            case UnaryExpression unary:
                var unaryValue = Evaluate(current, unary.Value, state);

                if (unary.Operation == "-" && TryNumber(unaryValue, out var number)) 
                    return -number;

                if (unary.Operation == "!" || unary.Operation.Equals("not", StringComparison.OrdinalIgnoreCase))
                    return !IsTruthy(unaryValue);

                throw new ScriptRuntimeException($"Operator '{unary.Operation}' cannot be used with this value.");

            case BinaryExpression binary:
                return EvaluateBinary(current, binary, state);

            default:
                throw new ScriptRuntimeException("Unsupported expression.");
        }
    }

    private object? EvaluateBinary(ScriptInfo current, BinaryExpression expression, RunState state)
    {
        var left = Evaluate(current, expression.Left, state);

        if (expression.Operation.Equals("and", StringComparison.OrdinalIgnoreCase) || expression.Operation == "&&")
            return IsTruthy(left) && IsTruthy(Evaluate(current, expression.Right, state));

        if (expression.Operation.Equals("or", StringComparison.OrdinalIgnoreCase) || expression.Operation == "||")
            return IsTruthy(left) || IsTruthy(Evaluate(current, expression.Right, state));

        var right = Evaluate(current, expression.Right, state);

        if (expression.Operation == "+" && (left is string || right is string)) 
            return ToScriptString(left) + ToScriptString(right);

        if (expression.Operation is "==" or "!=")
        {
            var equal = ReferenceEquals(left, right)
                || left is string leftString && right is string rightString && leftString == rightString
                || left is bool leftBoolean && right is bool rightBoolean && leftBoolean == rightBoolean
                || TryNumber(left, out var leftNumber) && TryNumber(right, out var rightNumber) && leftNumber.Equals(rightNumber);

            return expression.Operation == "==" ? equal : !equal;
        }

        if (expression.Operation is "+" or "-" or "*" or "/" or "%" or "<" or ">" or "<=" or ">=")
        {
            if (!TryNumber(left, out var a) || !TryNumber(right, out var b))
            {
                if (left is string leftText && right is string rightText && expression.Operation is "<" or ">" or "<=" or ">=")
                {
                    var comparison = string.Compare(leftText, rightText, StringComparison.Ordinal);
                    return expression.Operation switch { "<" => comparison < 0, ">" => comparison > 0, "<=" => comparison <= 0, _ => comparison >= 0 };
                }

                throw new ScriptRuntimeException($"Operator '{expression.Operation}' requires numeric values.");
            }

            return expression.Operation switch
            {
                "+" => a + b,
                "-" => a - b,
                "*" => a * b,
                "/" when b != 0 => a / b,
                "/" => throw new ScriptRuntimeException("Division by zero."),
                "%" when b != 0 => a % b,
                "%" => throw new ScriptRuntimeException("Division by zero."),
                "<" => a < b,
                ">" => a > b,
                "<=" => a <= b,
                _ => a >= b
            };
        }

        throw new ScriptRuntimeException($"Unknown operator '{expression.Operation}'.");
    }

    private void SetPath(ScriptInfo current, string path, object? value, RunState state)
    {
        var parts = path.Split('.');

        if (parts[0].Equals("context", StringComparison.OrdinalIgnoreCase))
        {
            state.Context.SetOutput(parts[1], value);
        }
        else
        {
            var target = parts[0].Equals("self", StringComparison.OrdinalIgnoreCase) 
                ? current 
                : Scripts[parts[0]];

            target.Properties[parts[1]] = value;
        }
    }

    private static bool TryNumber(object? value, out double number)
    {
        switch (value)
        {
            case byte item:
                number = item;
                return true;

            case sbyte item: 
                number = item; 
                return true;

            case short item:
                number = item; 
                return true;

            case ushort item: 
                number = item; 
                return true;

            case int item: 
                number = item;
                return true;

            case uint item: 
                number = item;
                return true;

            case long item: 
                number = item; 
                return true;

            case ulong item: 
                number = item; 
                return true;

            case float item: 
                number = item;
                return true;

            case double item: 
                number = item; 
                return true;

            case decimal item: number = (double)item; 
                return true;

            default: number = 0; return false;
        }
    }

    private static string ToScriptString(object? value) => value switch
    {
        null => string.Empty,
        string text => text,
        bool boolean => boolean ? "true" : "false",
        _ when TryNumber(value, out var number) => number.ToString(CultureInfo.InvariantCulture),
        _ => throw new ScriptRuntimeException("Only strings, numbers, booleans, and null can be concatenated.")
    };

    private static bool IsTruthy(object? value) => value switch
    {
        null => false,
        bool boolean => boolean,
        string text => text.Length > 0,
        _ when TryNumber(value, out var number) => number != 0,
        _ => true
    };

    private static bool ScriptValuesEqual(object? left, object? right) =>
        ReferenceEquals(left, right)
        || left is string leftString && right is string rightString && leftString == rightString
        || left is bool leftBoolean && right is bool rightBoolean && leftBoolean == rightBoolean
        || TryNumber(left, out var leftNumber) && TryNumber(right, out var rightNumber) && leftNumber.Equals(rightNumber);

    private static int RequireInt32(object? value, string functionName)
    {
        var number = RequireNumber(value, functionName);
        if (number < int.MinValue || number > int.MaxValue || number != Math.Truncate(number))
            throw new ScriptRuntimeException($"{functionName} expects 32-bit integer arguments.");

        return (int)number;
    }

    private static ExPlayer RequirePlayer(object? value, string functionName)
    {
        if (value is ExPlayer player)
            return player;

        throw new ScriptRuntimeException($"{functionName} expects an ExPlayer argument.");
    }

    private static string RequireString(object? value, string functionName)
    {
        if (value is string text && !string.IsNullOrWhiteSpace(text))
            return text;

        throw new ScriptRuntimeException($"{functionName} expects a non-empty string argument.");
    }

    private static double RequireNumber(object? value, string functionName)
    {
        if (TryNumber(value, out var number) && !double.IsNaN(number) && !double.IsInfinity(number))
            return number;

        throw new ScriptRuntimeException($"{functionName} expects a finite numeric argument.");
    }

    private static int RequireInteger(object? value, string functionName)
    {
        var number = RequireNumber(value, functionName);
        if (number < 0 || number > int.MaxValue || number != Math.Truncate(number))
            throw new ScriptRuntimeException($"{functionName} expects a non-negative integer index.");

        return (int)number;
    }

    private static ExPlayer GetPlayerAtIndex(int index)
    {
        var players = ExPlayer.Players.ToList();
        if (index >= players.Count)
            throw new ScriptRuntimeException($"Player index {index} is outside the current player list.");

        return players[index];
    }

    private static object? GetPlayerProperty(ExPlayer? player, string propertyName)
    {
        if (player == null)
            throw new ScriptRuntimeException($"Player property '{propertyName}' requires a player in the script context.");

        return propertyName.ToLowerInvariant() switch
        {
            "nickname" => player.Nickname,
            "userid" => player.UserId,
            "isalive" => player.IsAlive,
            "isscp" => player.IsSCP,
            "istutorial" => player.IsTutorial,
            _ => throw new ScriptRuntimeException($"Player has no readable property '{propertyName}'.")
        };
    }

    private static bool IsPlayerProperty(string propertyName) => propertyName.ToLowerInvariant() is "nickname" or "userid" or "isalive" or "isscp" or "istutorial";
}
