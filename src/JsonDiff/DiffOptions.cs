namespace JsonDiff;

/// <summary>
/// Controls how arrays are compared during diff operations.
/// </summary>
public enum ArrayComparison
{
    /// <summary>
    /// Arrays are compared by their index positions (default behavior).
    /// This maintains backward compatibility with existing code.
    /// </summary>
    Ordered,

    /// <summary>
    /// Arrays are compared as multisets (unordered collections).
    /// Elements are matched by deep equality, and only genuine additions/removals are reported.
    /// Order differences are ignored.
    /// </summary>
    Unordered,

    /// <summary>
    /// Arrays are compared by matching elements using a key selector path.
    /// Elements with matching keys are compared by their content, and only differences
    /// in matched elements are reported. This treats moved elements as changes rather than
    /// Remove+Add pairs.
    /// </summary>
    KeyedBy
}

/// <summary>
/// Controls how JSON numbers are compared for equality.
/// </summary>
public enum NumberComparison
{
    /// <summary>
    /// Numbers are equal only when their raw JSON text matches exactly.
    /// Under this mode <c>1</c> and <c>1.0</c> are reported as different values.
    /// </summary>
    Exact,

    /// <summary>
    /// Numbers are compared by numeric value: <c>1</c>, <c>1.0</c> and <c>1e0</c> are equal,
    /// as are <c>100</c> and <c>1e2</c>, and <c>0</c> and <c>-0</c>.
    /// Values are compared as <see cref="decimal"/> when both parse (preserving precision
    /// that <see cref="double"/> would round away); values outside the decimal range
    /// (e.g. <c>1e400</c>) fall back to <see cref="double"/> and finally to raw-text comparison.
    /// </summary>
    Semantic
}

/// <summary>
/// Tunables for a diff run.
/// </summary>
public sealed class DiffOptions : IDiffOptions
{
    /// <summary>
    /// When <c>true</c>, numbers that are numerically equal but written differently
    /// (e.g. <c>1</c> vs <c>1.0</c> vs <c>1e0</c>) are treated as equal.
    /// Defaults to <c>true</c>.
    /// </summary>
    public bool NumericTolerance { get; init; } = true;

    /// <summary>
    /// Strategy used to compare JSON numbers.
    /// <see cref="JsonDiff.NumberComparison.Semantic"/> (the default) treats numerically-equal
    /// values with different lexical forms (<c>1</c> vs <c>1.0</c>, <c>100</c> vs <c>1e2</c>,
    /// <c>0</c> vs <c>-0</c>) as equal, using <see cref="decimal"/> precision where possible.
    /// <see cref="JsonDiff.NumberComparison.Exact"/> requires identical raw JSON text.
    /// Applies only when <see cref="NumericTolerance"/> is <c>true</c>; when it is <c>false</c>,
    /// numbers are always compared by raw text.
    /// </summary>
    public NumberComparison NumberComparison { get; init; } = NumberComparison.Semantic;

    /// <summary>
    /// When <c>true</c>, object property names are compared case-insensitively.
    /// Defaults to <c>false</c>.
    /// </summary>
    public bool IgnorePropertyCase { get; init; }

    /// <summary>
    /// Maximum depth to traverse when diffing nested objects/arrays.
    /// When <c>null</c>, no limit is applied (unlimited depth).
    /// Defaults to <c>null</c>.
    /// </summary>
    public int? MaxDepth { get; init; }

    /// <summary>
    /// When <c>true</c>, arrays that differ in length are checked for shift patterns.
    /// If the shorter array matches a prefix or suffix of the longer array, only the extra
    /// elements are reported as Added/Removed at the correct indices.
    /// Defaults to <c>false</c> to preserve existing behavior.
    /// </summary>
    public bool DetectArrayShifts { get; init; }

    /// <summary>
    /// Controls how arrays are compared during diff operations.
    /// Defaults to <see cref="ArrayComparison.Ordered"/> for backward compatibility.
    /// </summary>
    public ArrayComparison ArrayComparison { get; init; } = ArrayComparison.Ordered;

    /// <summary>
    /// JSON-Pointer path to a property to use as a key when <see cref="ArrayComparison.KeyedBy"/> is enabled.
    /// For example, "/id" would match array elements by their "id" property.
    /// Defaults to <c>null</c>.
    /// </summary>
    public string? ArrayKeySelector { get; init; }

    /// <summary>
    /// Maximum array size (number of elements) for which array shift detection will be attempted.
    /// When arrays are larger than this size and <see cref="DetectArrayShifts"/> is enabled,
    /// the algorithm falls back to positional diffing for performance.
    /// Defaults to <c>1000</c>.
    /// </summary>
    /// <remarks>
    /// Array shift detection uses O(n²) deep comparison in the worst case.
    /// For arrays larger than this threshold, the performance impact becomes prohibitive.
    /// Set to <c>null</c> to disable the size check and always attempt shift detection.
    /// </remarks>
    public int? MaxArrayShiftDetectionSize { get; init; } = 1000;

    /// <summary>
    /// Maximum number of changes to report. Reporting one more change than this throws instead of truncating.
    /// When <c>null</c>, no limit is applied (unlimited changes).
    /// Defaults to <c>null</c>.
    /// </summary>
    /// <remarks>
    /// This protects against pathological documents that differ in every leaf node,
    /// which could otherwise consume excessive memory and CPU.
    /// When the limit is exceeded, a <see cref="JsonDiffLimitExceededException"/> is thrown.
    /// </remarks>
    public int? MaxChanges { get; init; }

    /// <summary>
    /// Maximum total number of JSON nodes (objects, arrays, values) to traverse during diff operations.
    /// This includes all nested objects, arrays, and primitive values.
    /// When <c>null</c>, no limit is applied (unlimited nodes).
    /// Defaults to <c>100000</c> (100k nodes) to prevent DoS from untrusted JSON documents.
    /// </summary>
    /// <remarks>
    /// A single JSON document can contain a very large number of nodes when it has many properties
    /// or elements. For example, an object with 50,000 properties or an array with 50,000 elements
    /// would exceed this limit. This protects against memory exhaustion attacks from wide documents.
    /// When the limit is exceeded, a <see cref="JsonDiffLimitExceededException"/> is thrown.
    /// </remarks>
    public int? MaxNodeCount { get; init; } = 100_000;

    /// <summary>
    /// Validates this instance, throwing if it contains an invalid value or an invalid combination of options.
    /// </summary>
    /// <remarks>
    /// Every diff and deep-equality entry point calls this before parsing or traversing any input,
    /// so invalid options fail immediately. Call it directly to check a configuration up front.
    /// Checks performed:
    /// <list type="bullet">
    /// <item><see cref="MaxDepth"/>, <see cref="MaxNodeCount"/>, <see cref="MaxChanges"/> and
    /// <see cref="MaxArrayShiftDetectionSize"/> must be positive when set.</item>
    /// <item><see cref="ArrayComparison"/> and <see cref="NumberComparison"/> must be defined enum values.</item>
    /// <item><see cref="ArrayComparison.KeyedBy"/> requires a non-blank <see cref="ArrayKeySelector"/>.</item>
    /// <item><see cref="ArrayKeySelector"/> may only be set with <see cref="ArrayComparison.KeyedBy"/>.</item>
    /// <item><see cref="DetectArrayShifts"/> may only be enabled with <see cref="ArrayComparison.Ordered"/>,
    /// because shift detection reports index-based changes and would override the selected comparison.</item>
    /// </list>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">A numeric limit is not positive, or an enum value is undefined.
    /// The <see cref="ArgumentException.ParamName"/> is the name of the offending property.</exception>
    /// <exception cref="ArgumentException">Options conflict with each other, or a required option is missing.
    /// The <see cref="ArgumentException.ParamName"/> is the name of the offending property.</exception>
    public void Validate()
    {
        ValidatePositiveOrNull(MaxDepth, nameof(MaxDepth));
        ValidatePositiveOrNull(MaxNodeCount, nameof(MaxNodeCount));
        ValidatePositiveOrNull(MaxChanges, nameof(MaxChanges));
        ValidatePositiveOrNull(MaxArrayShiftDetectionSize, nameof(MaxArrayShiftDetectionSize));

        if (!Enum.IsDefined(ArrayComparison))
        {
            throw new ArgumentOutOfRangeException(nameof(ArrayComparison), ArrayComparison, "ArrayComparison must be a defined value.");
        }

        if (!Enum.IsDefined(NumberComparison))
        {
            throw new ArgumentOutOfRangeException(nameof(NumberComparison), NumberComparison, "NumberComparison must be a defined value.");
        }

        if (ArrayComparison == ArrayComparison.KeyedBy)
        {
            if (string.IsNullOrWhiteSpace(ArrayKeySelector))
            {
                throw new ArgumentException("ArrayKeySelector must be a non-blank path when ArrayComparison is KeyedBy.", nameof(ArrayKeySelector));
            }
        }
        else if (ArrayKeySelector is not null)
        {
            throw new ArgumentException("ArrayKeySelector can only be set when ArrayComparison is KeyedBy.", nameof(ArrayKeySelector));
        }

        if (DetectArrayShifts && ArrayComparison != ArrayComparison.Ordered)
        {
            throw new ArgumentException("DetectArrayShifts can only be enabled when ArrayComparison is Ordered.", nameof(DetectArrayShifts));
        }
    }

    /// <summary>
    /// Creates a new <see cref="DiffOptionsBuilder"/> for fluent construction of <see cref="DiffOptions"/>.
    /// Each call returns a new builder.
    /// </summary>
    /// <returns>A new builder with no options set.</returns>
    public static DiffOptionsBuilder CreateBuilder() => new();

    /// <summary>
    /// Returns <paramref name="options"/>, or <see cref="Default"/> when it is null, after validating it.
    /// </summary>
    internal static DiffOptions Resolve(DiffOptions? options)
    {
        options ??= Default;
        options.Validate();
        return options;
    }

    private static void ValidatePositiveOrNull(int? value, string propertyName)
    {
        if (value.HasValue && value.Value <= 0)
        {
            throw new ArgumentOutOfRangeException(propertyName, value, $"{propertyName} must be a positive integer or null.");
        }
    }

    internal static readonly DiffOptions Default = new();
}
