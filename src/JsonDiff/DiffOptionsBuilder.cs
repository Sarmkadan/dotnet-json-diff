namespace JsonDiff;

/// <summary>
/// Fluent builder for <see cref="DiffOptions"/>. Each method sets one option and returns the same builder.
/// Obtain an instance from <see cref="DiffOptions.CreateBuilder"/>.
/// </summary>
/// <remarks>
/// Options not touched by the builder keep their <see cref="DiffOptions"/> defaults.
/// <see cref="Build"/> validates the result, so invalid combinations fail there rather than at diff time.
/// The builder is not thread-safe.
/// </remarks>
public sealed class DiffOptionsBuilder
{
    private ArrayComparison _arrayComparison = ArrayComparison.Ordered;
    private bool _ignorePropertyCase;
    private int? _maxDepth;

    internal DiffOptionsBuilder()
    {
    }

    /// <summary>
    /// Compares arrays as unordered multisets, so element order differences are ignored.
    /// Sets <see cref="DiffOptions.ArrayComparison"/> to <see cref="ArrayComparison.Unordered"/>.
    /// </summary>
    /// <returns>This builder.</returns>
    public DiffOptionsBuilder IgnoreArrayOrder()
    {
        _arrayComparison = ArrayComparison.Unordered;
        return this;
    }

    /// <summary>
    /// Compares object property names case-insensitively.
    /// Sets <see cref="DiffOptions.IgnorePropertyCase"/> to <c>true</c>.
    /// </summary>
    /// <returns>This builder.</returns>
    public DiffOptionsBuilder IgnoreCase()
    {
        _ignorePropertyCase = true;
        return this;
    }

    /// <summary>
    /// Limits how deep nested objects and arrays are traversed.
    /// </summary>
    /// <param name="maxDepth">Maximum nesting depth. Must be positive; a non-positive value is rejected by <see cref="Build"/>.</param>
    /// <returns>This builder.</returns>
    public DiffOptionsBuilder MaxDepth(int maxDepth)
    {
        _maxDepth = maxDepth;
        return this;
    }

    /// <summary>
    /// Creates a <see cref="DiffOptions"/> from the values set so far. Each call returns a new instance;
    /// later calls on this builder do not affect instances already built.
    /// </summary>
    /// <returns>A validated <see cref="DiffOptions"/> instance.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is out of range, such as a non-positive <see cref="MaxDepth(int)"/>.</exception>
    public DiffOptions Build()
    {
        var options = new DiffOptions
        {
            ArrayComparison = _arrayComparison,
            IgnorePropertyCase = _ignorePropertyCase,
            MaxDepth = _maxDepth,
        };

        options.Validate();
        return options;
    }
}
