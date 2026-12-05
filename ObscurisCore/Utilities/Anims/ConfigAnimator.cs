using LabExtended.Core;

using MEC;

using UnityEngine;

namespace ObscurisCore.Utilities.Anims;

/// <summary>
/// Coordinates position and rotation animations for registered objects.
/// </summary>
/// <typeparam name="T">The type of objects managed by the animator.</typeparam>
public class ConfigAnimator<T>
{
    /// <summary>
    /// Represents a single step in an animation sequence.
    /// </summary>
    public class Frame
    {
        /// <summary>
        /// Gets or sets the object value.
        /// </summary>
        public string Object { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the axis.
        /// </summary>
        public char Axis { get; set; }

        /// <summary>
        /// Gets or sets the number of times an animation repeats.
        /// </summary>
        public int? Repeat { get; set; }

        /// <summary>
        /// Gets or sets the wait duration.
        /// </summary>
        public float? Wait { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the item is local.
        /// </summary>
        public bool IsLocal { get; set; }

        /// <summary>
        /// Gets or sets the value.
        /// </summary>
        public float Value { get; set; }

        /// <summary>
        /// Gets or sets the duration.
        /// </summary>
        public float Duration { get; set; } = 1f;

        /// <summary>
        /// Gets or sets the animation property.
        /// </summary>
        public bool IsRotation { get; set; }

        /// <summary>
        /// Gets or sets whether animation rotation is specified by an angle.
        /// </summary>
        public bool RotateByAngle { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether elapsed time is used as the property value.
        /// </summary>
        public bool UseTimeAsValue { get; set; }

        /// <summary>
        /// Initializes a new instance of the Frame class.
        /// </summary>
        public Frame()
        {

        }

        /// <summary>
        /// Initializes a new frame with its target object, value, axis, timing, and transform settings.
        /// </summary>
        /// <param name="obj">The name or identifier of the target object.</param>
        /// <param name="value">The target value for the frame.</param>
        /// <param name="axis">The axis on which to apply the frame.</param>
        /// <param name="wait">The optional delay before applying the frame.</param>
        /// <param name="duration">The duration over which to apply the frame.</param>
        /// <param name="isLocal">Whether the frame uses local coordinates.</param>
        /// <param name="isRotation">Whether the frame represents a rotation.</param>
        public Frame(string obj, float value, char axis, int? repeat = null, float? wait = null, float duration = 1f, bool isLocal = false, bool isRotation = false, bool useTimeAsValue = false)
        {
            Object = obj;
            Value = value;
            Axis = axis;
            Repeat = repeat;
            Wait = wait;
            Duration = duration;
            IsLocal = isLocal;
            IsRotation = isRotation;
            UseTimeAsValue = useTimeAsValue;
        }
    }

    /// <summary>
    /// Gets a function that calculates a position from an item and a state.
    /// </summary>
    public Func<T, bool, Vector3>? GetPosition;

    /// <summary>
    /// Gets Euler angles from a value and an associated flag.
    /// </summary>
    public Func<T, bool, Vector3>? GetEulerAngles;

    /// <summary>
    /// Sets the position of an entity.
    /// </summary>
    public Action<T, Vector3, bool>? SetPosition;

    /// <summary>
    /// Gets or sets the callback used to set Euler angles.
    /// </summary>
    public Action<T, Vector3, bool>? SetEulerAngles;

    /// <summary>
    /// Gets the collection of objects keyed by name.
    /// </summary>
    public Dictionary<string, T> Objects = new();

    /// <summary>
    /// Gets or sets the dictionary of named frames used by the animation steps.
    /// </summary>
    public Dictionary<string, Frame> Steps = new();

    /// <summary>
    /// Plays a sequence of animation frames.
    /// </summary>
    /// <param name="steps">The animation frames to play.</param>
    /// <returns>A handle for the running coroutine.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="steps"/> is <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Thrown when a frame references an object that is not registered.</exception>
    public CoroutineHandle Play(IEnumerable<Frame> steps)
    {
        if (steps == null)
            throw new ArgumentNullException(nameof(steps));

        var sequence = new List<Frame>();

        foreach (var step in steps)
        {
            ValidateStep(step);

            if (!Objects.TryGetValue(step.Object, out var target) || target == null)
                throw new KeyNotFoundException($"No object is registered as '{step.Object}'.");

            sequence.Add(step);
        }

        return Timing.RunCoroutine(PlaySequence(sequence));
    }

    /// <summary>
    /// Starts the target animation using the specified frame step.
    /// </summary>
    /// <param name="target">The target whose animation is run.</param>
    /// <param name="step">The frame step used to advance the animation.</param>
    /// <returns>A handle for the running coroutine.</returns>
    /// <exception cref="ArgumentNullException">Thrown when target is null.</exception>
    public CoroutineHandle Play(T target, Frame step)
    {
        if (target == null)
            throw new ArgumentNullException(nameof(target));

        ValidateStep(step);
        return Timing.RunCoroutine(Animate(target, step));
    }

    private static void ValidateStep(Frame step)
    {
        if (step == null)
            throw new ArgumentNullException(nameof(step));

        if (step.Axis != 'x' && step.Axis != 'y' && step.Axis != 'z' && step.Axis != 'w')
            throw new ArgumentOutOfRangeException(nameof(step.Axis), "Axis must be X, Y, Z or W.");

        if (step.Duration < 0f || float.IsNaN(step.Duration) || float.IsInfinity(step.Duration))
            throw new ArgumentOutOfRangeException(nameof(step.Duration), "Duration must be a finite, non-negative value.");

        if (step.Wait < 0f || float.IsNaN(step.Wait.GetValueOrDefault()) || float.IsInfinity(step.Wait.GetValueOrDefault()))
            throw new ArgumentOutOfRangeException(nameof(step.Wait), "Wait must be a finite, non-negative value.");
    }

    private IEnumerator<float> PlaySequence(IEnumerable<Frame> sequence)
    {
        foreach (var step in sequence)
        {
            yield return Timing.WaitUntilDone(Timing.RunCoroutine(Animate(Objects[step.Object], step)));
        }
    }

    private IEnumerator<float> Animate(T target, Frame step)
    {
        var repeat = step.Repeat ?? 1;

        for (var x = 0; x < repeat; x++)
        {
            if (step.Wait.GetValueOrDefault() > 0f)
                yield return Timing.WaitForSeconds(step.Wait.Value);

            var stepValue = step.UseTimeAsValue 
                ? Time.deltaTime 
                : step.Value;

            var value = !step.IsRotation
                ? GetPosition(target, step.IsLocal)
                : GetEulerAngles(target, step.IsLocal);

            var start = GetAxis(value, step.Axis);

            var end = step.IsRotation && step.RotateByAngle
                ? start + stepValue
                : stepValue;

            var elapsed = 0f;

            while (elapsed < step.Duration)
            {
                var progress = elapsed / step.Duration;

                var current = step.IsRotation && !step.RotateByAngle
                    ? Mathf.LerpAngle(start, end, progress)
                    : Mathf.Lerp(start, end, progress);

                if (!step.IsRotation)
                    current = GetAxis(GetPosition(target, step.IsLocal), step.Axis) + stepValue;

                value = SetAxis(value, step.Axis, current);

                if (!step.IsRotation)
                {
                    SetPosition(target, value, step.IsLocal);
                }
                else
                {
                    SetEulerAngles(target, value, step.IsLocal);
                }

                elapsed += Time.deltaTime;
                yield return Timing.WaitForOneFrame;
            }

            value = SetAxis(value, step.Axis, end);

            if (!step.IsRotation)
            {
                SetPosition(target, value, step.IsLocal);
            }
            else
            {
                SetEulerAngles(target, value, step.IsLocal);
            }

            if (!step.Repeat.HasValue)
                break;
        }
    }

    private static float GetAxis(Vector3 value, char axis) => axis switch
    {
        'x' => value.x,
        'y' => value.y,
        'z' => value.z,

        _ => throw new InvalidOperationException($"Unknown axis: {axis}")
    };

    private static Vector3 SetAxis(Vector3 value, char axis, float component)
    {
        switch (axis)
        {
            case 'x':
                value.x = component;
                break;

            case 'y':
                value.y = component;
                break;

            case 'z':
                value.z = component;
                break;

            default:
                throw new InvalidOperationException($"Unknown axis: {axis}");
        }

        return value;
    }

    /// <summary>
    /// Attempts to parse each frame and add successfully parsed frames to the target collection.
    /// </summary>
    /// <param name="frames">The frame representations to parse.</param>
    /// <param name="target">The collection that receives successfully parsed frames.</param>
    /// <returns><see langword="true"/> when at least one frame has been parsed and added to the target collection; otherwise,
    /// <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="frames"/> or <paramref name="target"/> is <see langword="null"/>.</exception>
    public static bool TryParseFrames(IEnumerable<string> frames, ICollection<Frame> target)
    {
        if (frames == null)
            throw new ArgumentNullException(nameof(frames));

        if (target == null)
            throw new ArgumentNullException(nameof(target));

        foreach (var frame in frames)
        {
            if (TryParseFrame(frame, out var parsed))
            {
                target.Add(parsed);
            }
            else
            {
                ApiLog.Warn("ConfigAnimator", $"Failed to parse frame: &3{frame}&r");
            }
        }

        return target.Count > 0;
    }

    /// <summary>
    /// Attempts to parse an animation frame definition.
    /// </summary>
    /// <param name="frame">The semicolon-separated frame definition.</param>
    /// <param name="result">When this method returns, contains the parsed frame if parsing succeeds; otherwise, null.</param>
    /// <returns>true if the frame contains an object and a nonzero value; otherwise, false.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="frame"/> is null or empty.</exception>
    public static bool TryParseFrame(string frame, out Frame result)
    {
        if (string.IsNullOrEmpty(frame))
            throw new ArgumentNullException(nameof(frame));

        var parts = frame.Split(';');

        result = new();

        foreach (var part in parts)
        {
            var trim = part.Trim();
            var lower = trim.ToLowerInvariant();

            if (lower.StartsWith("object="))
            {
                result.Object = trim.Substring(7);
            }
            else if (lower.StartsWith("value="))
            {
                if (!float.TryParse(trim.Substring(6), out var value))
                {
                    ApiLog.Warn("ConfigAnimator", $"Invalid value for value: &3{trim.Substring(6)}&r");
                    continue;
                }

                result.Value = value;
            }
            else if (lower.StartsWith("axis="))
            {
                var axisClear = trim.Substring(5).ToLowerInvariant();

                if (string.IsNullOrEmpty(axisClear))
                {
                    ApiLog.Warn("ConfigAnimator", $"Invalid value for axis!");
                    continue;
                }

                result.Axis = axisClear[0];
            }
            else if (lower.StartsWith("wait="))
            {
                if (!float.TryParse(trim.Substring(5), out var wait) || wait < 0f)
                {
                    ApiLog.Warn("ConfigAnimator", $"Invalid value for wait: &3{trim.Substring(5)}&r");
                    continue;
                }

                result.Wait = wait;
            }
            else if (lower.StartsWith("duration="))
            {
                if (!float.TryParse(trim.Substring(9), out var duration) || duration < 0f)
                {
                    ApiLog.Warn("ConfigAnimator", $"Invalid value for duration: &3{trim.Substring(9)}&r");
                    continue;
                }

                result.Duration = duration;
            }
            else if (lower.StartsWith("repeat="))
            {
                if (!int.TryParse(trim.Substring(7), out var repeat) || repeat < 1)
                {
                    ApiLog.Warn("ConfigAnimator", $"Invalid value for repeat: &3{trim.Substring(7)}&r");
                    continue;
                }

                result.Repeat = repeat;
            }
            else if (lower.Contains("islocal="))
            {
                result.IsLocal = true;
            }
            else if (lower.Contains("isrotation"))
            {
                result.IsRotation = true;
            }
            else if (lower.Contains("rotatebyangle"))
            {
                result.RotateByAngle = true;
            }
            else if (lower.Contains("usetime"))
            {
                result.UseTimeAsValue = true;
            }
            else
            {
                ApiLog.Warn("ConfigAnimator", $"Unknown frame property: &3{trim}&r");
                return false;
            }
        }

        if (string.IsNullOrEmpty(result.Object))
        {
            ApiLog.Warn("ConfigAnimator", "Frame must specify an object.");

            result = null!;
            return false;
        }

        if (result.Value > 0f || result.Value < 0f || result.UseTimeAsValue)
        {
            return true;
        }
        else
        {
            ApiLog.Warn("ConfigAnimator", "Frame must specify a value.");

            result = null!;
            return false;
        }
    }
}
