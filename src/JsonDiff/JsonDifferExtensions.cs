using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace JsonDiff;

/// <summary>
/// Provides extension methods for <see cref="JsonDiffer"/> to support additional input types
/// and offer a coherent entry-point API for JSON diff operations.
/// </summary>
public static class JsonDifferExtensions
{
    /// <summary>
    /// Diffs two JSON strings.
    /// </summary>
    /// <remarks>
    /// If either JSON string contains duplicate object keys, the last occurrence wins,
    /// consistent with System.Text.Json's dictionary deserialization behavior.
    /// </remarks>
    /// <param name="left">The left JSON string to compare. Must not be null or empty.</param>
    /// <param name="right">The right JSON string to compare. Must not be null or empty.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns>A list of changes between the two JSON documents.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="left"/> or <paramref name="right"/> is empty or consists only of whitespace.</exception>
    /// <exception cref="JsonDiffException">Either input is not valid JSON.</exception>
    public static IReadOnlyList<JsonChange> Diff(this string left, string right, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentException.ThrowIfNullOrEmpty(left.Trim(), nameof(left));
        ArgumentException.ThrowIfNullOrEmpty(right.Trim(), nameof(right));

        try
        {
            using var l = JsonDocument.Parse(left);
            using var r = JsonDocument.Parse(right);
            return JsonDiffer.Diff(l.RootElement, r.RootElement, options);
        }
        catch (JsonException ex)
        {
            throw new JsonDiffException("Either input is not valid JSON.", ex);
        }
    }

    /// <summary>
    /// Diffs two JSON strings represented as UTF-8 bytes.
    /// </summary>
    /// <param name="leftUtf8">The left JSON as UTF-8 bytes.</param>
    /// <param name="rightUtf8">The right JSON as UTF-8 bytes.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns>A list of changes between the two JSON documents.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="leftUtf8"/> or <paramref name="rightUtf8"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="leftUtf8"/> or <paramref name="rightUtf8"/> is empty.</exception>
    /// <exception cref="JsonDiffException">Either input is not valid JSON.</exception>
    public static IReadOnlyList<JsonChange> Diff(ReadOnlySpan<byte> leftUtf8, ReadOnlySpan<byte> rightUtf8, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ThrowIfEmpty(leftUtf8, nameof(leftUtf8));
        ThrowIfEmpty(rightUtf8, nameof(rightUtf8));

        using var l = ParseUtf8(leftUtf8);
        using var r = ParseUtf8(rightUtf8);
        return JsonDiffer.Diff(l.RootElement, r.RootElement, options);
    }

    /// <summary>
    /// Diffs two JSON strings read from streams.
    /// </summary>
    /// <param name="leftStream">Stream containing the left JSON.</param>
    /// <param name="rightStream">Stream containing the right JSON.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns>A list of changes between the two JSON documents.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="leftStream"/> or <paramref name="rightStream"/> is null.</exception>
    /// <exception cref="JsonDiffException">Either input is not valid JSON.</exception>
    /// <exception cref="IOException">Error reading from stream.</exception>
    public static IReadOnlyList<JsonChange> Diff(Stream leftStream, Stream rightStream, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(leftStream);
        ArgumentNullException.ThrowIfNull(rightStream);

        using var l = ParseStream(leftStream);
        using var r = ParseStream(rightStream);
        return JsonDiffer.Diff(l.RootElement, r.RootElement, options);
    }

    /// <summary>
    /// Asynchronously diffs two JSON documents read from streams, e.g. HTTP response bodies,
    /// without blocking on I/O or requiring an intermediate string allocation.
    /// </summary>
    /// <param name="leftStream">Stream containing the left JSON.</param>
    /// <param name="rightStream">Stream containing the right JSON.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <param name="cancellationToken">A token to cancel the asynchronous read/parse operations.</param>
    /// <returns>A task producing a list of changes between the two JSON documents.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="leftStream"/> or <paramref name="rightStream"/> is null.</exception>
    /// <exception cref="JsonDiffException">Either input is not valid JSON.</exception>
    /// <exception cref="IOException">Error reading from stream.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public static async Task<IReadOnlyList<JsonChange>> DiffAsync(Stream leftStream, Stream rightStream, DiffOptions? options = null, CancellationToken cancellationToken = default)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(leftStream);
        ArgumentNullException.ThrowIfNull(rightStream);

        using var l = await ParseStreamAsync(leftStream, cancellationToken).ConfigureAwait(false);
        using var r = await ParseStreamAsync(rightStream, cancellationToken).ConfigureAwait(false);
        return JsonDiffer.Diff(l.RootElement, r.RootElement, options, cancellationToken);
    }

    /// <summary>
    /// Diffs two JSON strings represented as <see cref="JsonNode"/> objects.
    /// </summary>
    /// <param name="left">The left JSON node to compare.</param>
    /// <param name="right">The right JSON node to compare.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns>A list of changes between the two JSON documents.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is null.</exception>
    /// <exception cref="JsonDiffException">Either node serializes to JSON that cannot be parsed.</exception>
    public static IReadOnlyList<JsonChange> Diff(JsonNode? left, JsonNode? right, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        using var lDoc = ParseText(left.ToJsonString());
        using var rDoc = ParseText(right.ToJsonString());
        return JsonDiffer.Diff(lDoc.RootElement, rDoc.RootElement, options);
    }

    /// <summary>
    /// Diffs a JSON string against a <see cref="JsonElement"/>.
    /// </summary>
    /// <param name="leftJson">The left JSON string. Must not be null or empty.</param>
    /// <param name="right">The right <see cref="JsonElement"/>.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns>A list of changes between the two JSON documents.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="leftJson"/> or <paramref name="right"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="leftJson"/> is empty or consists only of whitespace.</exception>
    /// <exception cref="JsonDiffException">Left input is not valid JSON.</exception>
    public static IReadOnlyList<JsonChange> Diff(this string leftJson, JsonElement right, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(leftJson);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentException.ThrowIfNullOrEmpty(leftJson.Trim(), nameof(leftJson));

        using var l = JsonDocument.Parse(leftJson);
        return JsonDiffer.Diff(l.RootElement, right, options);
    }

    /// <summary>
    /// Diffs a <see cref="JsonElement"/> against a JSON string.
    /// </summary>
    /// <param name="left">The left <see cref="JsonElement"/>.</param>
    /// <param name="rightJson">The right JSON string. Must not be null or empty.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns>A list of changes between the two JSON documents.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="rightJson"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="rightJson"/> is empty or consists only of whitespace.</exception>
    /// <exception cref="JsonDiffException">Right input is not valid JSON.</exception>
    public static IReadOnlyList<JsonChange> Diff(JsonElement left, string rightJson, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(rightJson);
        ArgumentException.ThrowIfNullOrEmpty(rightJson.Trim(), nameof(rightJson));

        using var r = JsonDocument.Parse(rightJson);
        return JsonDiffer.Diff(left, r.RootElement, options);
    }

    /// <summary>
    /// Diffs two already-parsed <see cref="JsonDocument"/> instances.
    /// </summary>
    /// <param name="left">The left JSON document to compare.</param>
    /// <param name="right">The right JSON document to compare.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns>A list of changes between the two JSON documents.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is null.</exception>
    public static IReadOnlyList<JsonChange> Diff(this JsonDocument left, JsonDocument right, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        return JsonDiffer.Diff(left.RootElement, right.RootElement, options);
    }

    /// <summary>
    /// Diffs a <see cref="JsonDocument"/> against a <see cref="JsonElement"/>, e.g. an
    /// already-parsed HTTP response body compared against an in-memory expected fragment.
    /// </summary>
    /// <param name="left">The left <see cref="JsonDocument"/>.</param>
    /// <param name="right">The right <see cref="JsonElement"/>.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns>A list of changes between the two JSON documents.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is null.</exception>
    public static IReadOnlyList<JsonChange> Diff(this JsonDocument left, JsonElement right, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        return JsonDiffer.Diff(left.RootElement, right, options);
    }

    /// <summary>
    /// Diffs a <see cref="JsonElement"/> against a <see cref="JsonDocument"/>, e.g. an
    /// in-memory expected fragment compared against an already-parsed HTTP response body.
    /// </summary>
    /// <param name="left">The left <see cref="JsonElement"/>.</param>
    /// <param name="right">The right <see cref="JsonDocument"/>.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns>A list of changes between the two JSON documents.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is null.</exception>
    public static IReadOnlyList<JsonChange> Diff(JsonElement left, JsonDocument right, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        return JsonDiffer.Diff(left, right.RootElement, options);
    }

    /// <summary>
    /// Determines whether two JSON strings are deeply equal (semantically equivalent).
    /// </summary>
    /// <remarks>
    /// If either JSON string contains duplicate object keys, the last occurrence wins,
    /// consistent with System.Text.Json's dictionary deserialization behavior.
    /// </remarks>
    /// <param name="left">The left JSON string to compare. Must not be null or empty.</param>
    /// <param name="right">The right JSON string to compare. Must not be null or empty.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns><c>true</c> if the documents are semantically equal; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="left"/> or <paramref name="right"/> is empty or consists only of whitespace.</exception>
    /// <exception cref="JsonDiffException">Either input is not valid JSON.</exception>
    public static bool DeepEquals(this string left, string right, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentException.ThrowIfNullOrEmpty(left.Trim(), nameof(left));
        ArgumentException.ThrowIfNullOrEmpty(right.Trim(), nameof(right));

        using var l = JsonDocument.Parse(left);
        using var r = JsonDocument.Parse(right);
        return JsonDiffer.DeepEquals(l.RootElement, r.RootElement, options);
    }

    /// <summary>
    /// Determines whether two JSON strings represented as UTF-8 bytes are deeply equal.
    /// </summary>
    /// <param name="leftUtf8">The left JSON as UTF-8 bytes.</param>
    /// <param name="rightUtf8">The right JSON as UTF-8 bytes.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns><c>true</c> if the documents are semantically equal; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="leftUtf8"/> or <paramref name="rightUtf8"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="leftUtf8"/> or <paramref name="rightUtf8"/> is empty.</exception>
    /// <exception cref="JsonDiffException">Either input is not valid JSON.</exception>
    public static bool DeepEquals(ReadOnlySpan<byte> leftUtf8, ReadOnlySpan<byte> rightUtf8, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ThrowIfEmpty(leftUtf8, nameof(leftUtf8));
        ThrowIfEmpty(rightUtf8, nameof(rightUtf8));

        using var l = ParseUtf8(leftUtf8);
        using var r = ParseUtf8(rightUtf8);
        return JsonDiffer.DeepEquals(l.RootElement, r.RootElement, options);
    }

    /// <summary>
    /// Determines whether two JSON strings read from streams are deeply equal.
    /// </summary>
    /// <param name="leftStream">Stream containing the left JSON.</param>
    /// <param name="rightStream">Stream containing the right JSON.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns><c>true</c> if the documents are semantically equal; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="leftStream"/> or <paramref name="rightStream"/> is null.</exception>
    /// <exception cref="JsonDiffException">Either input is not valid JSON.</exception>
    /// <exception cref="IOException">Error reading from stream.</exception>
    public static bool DeepEquals(Stream leftStream, Stream rightStream, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(leftStream);
        ArgumentNullException.ThrowIfNull(rightStream);

        using var l = ParseStream(leftStream);
        using var r = ParseStream(rightStream);
        return JsonDiffer.DeepEquals(l.RootElement, r.RootElement, options);
    }

    /// <summary>
    /// Asynchronously determines whether two JSON documents read from streams, e.g. HTTP response
    /// bodies, are deeply equal, without blocking on I/O or requiring an intermediate string allocation.
    /// </summary>
    /// <param name="leftStream">Stream containing the left JSON.</param>
    /// <param name="rightStream">Stream containing the right JSON.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <param name="cancellationToken">A token to cancel the asynchronous read/parse operations.</param>
    /// <returns>A task producing <c>true</c> if the documents are semantically equal; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="leftStream"/> or <paramref name="rightStream"/> is null.</exception>
    /// <exception cref="JsonDiffException">Either input is not valid JSON.</exception>
    /// <exception cref="IOException">Error reading from stream.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public static async Task<bool> DeepEqualsAsync(Stream leftStream, Stream rightStream, DiffOptions? options = null, CancellationToken cancellationToken = default)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(leftStream);
        ArgumentNullException.ThrowIfNull(rightStream);

        using var l = await ParseStreamAsync(leftStream, cancellationToken).ConfigureAwait(false);
        using var r = await ParseStreamAsync(rightStream, cancellationToken).ConfigureAwait(false);
        return JsonDiffer.DeepEquals(l.RootElement, r.RootElement, options);
    }

    /// <summary>
    /// Determines whether two <see cref="JsonNode"/> objects are deeply equal.
    /// </summary>
    /// <param name="left">The left JSON node to compare.</param>
    /// <param name="right">The right JSON node to compare.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns><c>true</c> if the nodes are semantically equal; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is null.</exception>
    /// <exception cref="JsonDiffException">Either node serializes to JSON that cannot be parsed.</exception>
    public static bool DeepEquals(JsonNode? left, JsonNode? right, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        using var lDoc = ParseText(left.ToJsonString());
        using var rDoc = ParseText(right.ToJsonString());
        return JsonDiffer.DeepEquals(lDoc.RootElement, rDoc.RootElement, options);
    }

    /// <summary>
    /// Determines whether a JSON string and a <see cref="JsonElement"/> are deeply equal.
    /// </summary>
    /// <param name="leftJson">The left JSON string. Must not be null or empty.</param>
    /// <param name="right">The right <see cref="JsonElement"/>.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns><c>true</c> if the documents are semantically equal; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="leftJson"/> or <paramref name="right"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="leftJson"/> is empty or consists only of whitespace.</exception>
    /// <exception cref="JsonDiffException">Left input is not valid JSON.</exception>
    public static bool DeepEquals(this string leftJson, JsonElement right, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(leftJson);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentException.ThrowIfNullOrEmpty(leftJson.Trim(), nameof(leftJson));

        using var l = JsonDocument.Parse(leftJson);
        return JsonDiffer.DeepEquals(l.RootElement, right, options);
    }

    /// <summary>
    /// Determines whether a <see cref="JsonElement"/> and a JSON string are deeply equal.
    /// </summary>
    /// <param name="left">The left <see cref="JsonElement"/>.</param>
    /// <param name="rightJson">The right JSON string. Must not be null or empty.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns><c>true</c> if the documents are semantically equal; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="rightJson"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="rightJson"/> is empty or consists only of whitespace.</exception>
    /// <exception cref="JsonDiffException">Right input is not valid JSON.</exception>
    public static bool DeepEquals(JsonElement left, string rightJson, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(rightJson);
        ArgumentException.ThrowIfNullOrEmpty(rightJson.Trim(), nameof(rightJson));

        using var r = JsonDocument.Parse(rightJson);
        return JsonDiffer.DeepEquals(left, r.RootElement, options);
    }

    /// <summary>
    /// Determines whether a <see cref="JsonDocument"/> and a <see cref="JsonElement"/> are deeply equal.
    /// </summary>
    /// <param name="left">The left <see cref="JsonDocument"/>.</param>
    /// <param name="right">The right <see cref="JsonElement"/>.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns><c>true</c> if the documents are semantically equal; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is null.</exception>
    public static bool DeepEquals(this JsonDocument left, JsonElement right, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        return JsonDiffer.DeepEquals(left.RootElement, right, options);
    }

    /// <summary>
    /// Determines whether a <see cref="JsonElement"/> and a <see cref="JsonDocument"/> are deeply equal.
    /// </summary>
    /// <param name="left">The left <see cref="JsonElement"/>.</param>
    /// <param name="right">The right <see cref="JsonDocument"/>.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns><c>true</c> if the documents are semantically equal; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is null.</exception>
    public static bool DeepEquals(JsonElement left, JsonDocument right, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        return JsonDiffer.DeepEquals(left, right.RootElement, options);
    }

    /// <summary>
    /// Determines whether two already-parsed <see cref="JsonDocument"/> instances are deeply equal.
    /// </summary>
    /// <param name="left">The left JSON document to compare.</param>
    /// <param name="right">The right JSON document to compare.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns><c>true</c> if the documents are semantically equal; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is null.</exception>
    public static bool DeepEquals(this JsonDocument left, JsonDocument right, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        return JsonDiffer.DeepEquals(left.RootElement, right.RootElement, options);
    }

    private static void ThrowIfEmpty(ReadOnlySpan<byte> utf8, string paramName)
    {
        if (utf8.IsEmpty)
        {
            throw new ArgumentException("Value cannot be empty.", paramName);
        }
    }

    private static JsonDocument ParseUtf8(ReadOnlySpan<byte> utf8)
    {
        var reader = new Utf8JsonReader(utf8);
        try
        {
            return JsonDocument.ParseValue(ref reader);
        }
        catch (JsonException ex)
        {
            throw InvalidJson(ex);
        }
    }

    private static JsonDocument ParseStream(Stream stream)
    {
        try
        {
            return JsonDocument.Parse(stream);
        }
        catch (JsonException ex)
        {
            throw InvalidJson(ex);
        }
    }

    private static async Task<JsonDocument> ParseStreamAsync(Stream stream, CancellationToken cancellationToken)
    {
        try
        {
            return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException ex)
        {
            throw InvalidJson(ex);
        }
    }

    private static JsonDocument ParseText(string json)
    {
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw InvalidJson(ex);
        }
    }

    private static JsonDiffException InvalidJson(JsonException ex) =>
        new("Either input is not valid JSON.", ex);
}
