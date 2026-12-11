using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace JsonDiff;

/// <summary>
/// Formats JSON differences as an RFC 7386 JSON Merge Patch document.
/// JSON Merge Patch replaces arrays as whole values and cannot represent edits to
/// individual array elements.
/// </summary>
/// <remarks>
/// <para>
/// A merge patch is itself a JSON document that is applied to a target by recursively
/// overlaying it on the target (RFC 7386, section 2):
/// </para>
/// <list type="bullet">
/// <item><description>If the patch is a JSON object, each member is applied to the target's
/// member of the same name. A member whose value is <c>null</c> removes that member from the
/// target. Other members are merged recursively, or assigned if the target member is not an object.</description></item>
/// <item><description>If the patch is any other JSON value (string, number, boolean, array), it replaces
/// the target entirely. Arrays are always replaced as a whole and are never merged element by element.</description></item>
/// </list>
/// <para>
/// Because of the null-as-delete rule, a merge patch cannot express the value <c>null</c> for a
/// member, and this formatter rejects such changes rather than silently emitting a removal. Callers
/// that must preserve explicit nulls or replace objects exactly should use
/// <see cref="JsonPatchFormatter"/> (RFC 6902) instead.
/// </para>
/// <para>
/// Each <see cref="JsonChange"/> is mapped as follows: <see cref="ChangeKind.Added"/> and
/// <see cref="ChangeKind.Changed"/> write <see cref="JsonChange.Right"/>, and
/// <see cref="ChangeKind.Removed"/> writes JSON <c>null</c>. Changes are grouped into a single
/// object tree, so the output for multiple changes under a shared parent is one nested object.
/// Changes at the root (path <c>""</c>) replace the whole document.
/// </para>
/// <para>
/// This class is static and stateless, and it performs no I/O. It does not validate that the output
/// applies cleanly to any particular target document.
/// </para>
/// </remarks>
/// <example>
/// <code language="csharp">
/// string left  = """{"name":"Ann","age":30,"city":"Oslo"}""";
/// string right = """{"name":"Ann","age":31}""";
///
/// var changes = JsonDiffer.Diff(left, right);
/// string patch = JsonMergePatchFormatter.ToJsonMergePatch(changes);
///
/// // patch == {"age":31,"city":null}
/// // Applying the patch to `left` (RFC 7386) yields `right`:
/// // "age" is overwritten with 31, and "city" is removed because its value is null.
/// </code>
/// </example>
public static class JsonMergePatchFormatter
{
    /// <summary>
    /// Renders the supplied changes as an RFC 7386 JSON Merge Patch document.
    /// Added and changed values are written from <see cref="JsonChange.Right"/>,
    /// while removed values are represented by JSON <see langword="null"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The output is a single JSON object (or a replacement value for a root change) with no
    /// whitespace. Each path segment becomes an object member. A later change for the same path,
    /// or for a descendant of a path already written, overwrites the earlier entry.
    /// </para>
    /// <para>
    /// A path segment that looks like an array index is rejected even when its parent is an
    /// object. The check treats <c>"-"</c>, <c>"0"</c>, and any positive integer without leading zeros as an
    /// index. For this reason, an object property named <c>"0"</c> cannot be formatted by this method.
    /// </para>
    /// <para>
    /// Changes with <see cref="ChangeKind.Moved"/> are not supported. Pass only changes produced by
    /// <see cref="JsonDiffer"/> or equivalent Added, Removed, and Changed changes.
    /// </para>
    /// </remarks>
    /// <param name="changes">The changes to format.</param>
    /// <returns>A JSON string containing the merge-patch document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="changes"/> is <c>null</c>.</exception>
    /// <exception cref="FormatException">
    /// Thrown when a change's <see cref="JsonChange.Path"/> is not a valid RFC 6901 JSON Pointer
    /// (for example, a non-empty path that does not begin with <c>/</c>, or an invalid <c>~</c> escape).
    /// </exception>
    /// <exception cref="NotSupportedException">
    /// Thrown when a path contains an array index. RFC 7386 can replace an entire
    /// array, but it cannot express an edit to an individual array element. Also thrown when an
    /// <see cref="ChangeKind.Added"/> or <see cref="ChangeKind.Changed"/> change's
    /// <see cref="JsonChange.Right"/> is JSON <c>null</c>, because a null member would be read as a removal.
    /// Also thrown for a <see cref="ChangeKind.Changed"/> change where both
    /// <see cref="JsonChange.Left"/> and <see cref="JsonChange.Right"/> are objects, because merging
    /// would keep keys that exist only in the left object. Also thrown when a change
    /// has a kind that this formatter does not handle (currently <see cref="ChangeKind.Moved"/>).
    /// </exception>
    /// <exception cref="JsonMergeException">
    /// Thrown when a <see cref="JsonException"/> or <see cref="InvalidOperationException"/> occurs while
    /// writing the merge patch. The original exception is the inner exception, and
    /// <see cref="JsonMergeException.Path"/> is the pointer of the node being written.
    /// </exception>
    public static string ToJsonMergePatch(IReadOnlyList<JsonChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);

        var root = new PatchNode();
        foreach (var change in changes)
        {
            var node = root;

            foreach (var segment in JsonPointer.Parse(change.Path).Segments)
            {
                if (IsArrayIndex(segment))
                {
                    throw new NotSupportedException(
                        $"JSON Merge Patch cannot express an edit to array element '{change.Path}'.");
                }

                node.HasValue = false;
                node = node.GetOrAdd(segment);
            }

            node.Children.Clear();
            node.HasValue = true;
            node.Value = ValueFor(change);
        }

        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream);
        WriteNode(writer, root, new List<string>());
        writer.Flush();

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static JsonElement? ValueFor(JsonChange change)
    {
        switch (change.Kind)
        {
            case ChangeKind.Removed:
                return null;

            case ChangeKind.Added or ChangeKind.Changed:
                if (change.Right is not { ValueKind: not JsonValueKind.Null } right)
                {
                    throw new NotSupportedException(
                        $"JSON Merge Patch cannot express a null value at '{change.Path}': a null member is read as a removal (RFC 7386). Use JsonPatchFormatter instead.");
                }

                if (change.Kind == ChangeKind.Changed
                    && right.ValueKind == JsonValueKind.Object
                    && change.Left is { ValueKind: JsonValueKind.Object })
                {
                    throw new NotSupportedException(
                        $"JSON Merge Patch cannot replace the object at '{change.Path}': a merge patch merges into the existing object, so keys missing from the new value would survive. Use JsonPatchFormatter instead.");
                }

                return right;

            default:
                throw new NotSupportedException($"Change kind '{change.Kind}' is not supported by JSON Merge Patch.");
        }
    }

    private static bool IsArrayIndex(string segment)
    {
        if (segment == "-")
        {
            return true;
        }

        if (segment == "0")
        {
            return true;
        }

        if (segment.Length == 0 || segment[0] < '1' || segment[0] > '9')
        {
            return false;
        }

        for (var i = 1; i < segment.Length; i++)
        {
            if (segment[i] < '0' || segment[i] > '9')
            {
                return false;
            }
        }

        return true;
    }

    private static void WriteNode(Utf8JsonWriter writer, PatchNode node, List<string> path)
    {
        try
        {
            if (node.HasValue)
            {
                if (node.Value.HasValue)
                {
                    node.Value.Value.WriteTo(writer);
                }
                else
                {
                    writer.WriteNullValue();
                }

                return;
            }

            writer.WriteStartObject();
            foreach (var child in node.Children)
            {
                writer.WritePropertyName(child.Key);
                path.Add(child.Key);
                WriteNode(writer, child.Value, path);
                path.RemoveAt(path.Count - 1);
            }

            writer.WriteEndObject();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            // Only the innermost frame sees the raw exception; outer frames see JsonMergeException and let it pass.
            var code = ex is JsonException
                ? JsonMergeException.ErrorCode.InvalidPatch
                : JsonMergeException.ErrorCode.InvalidOperation;

            throw new JsonMergeException(code, "Failed to write the JSON Merge Patch document.", ToPointer(path), ex);
        }
    }

    private static string ToPointer(List<string> segments)
    {
        var sb = new StringBuilder();
        foreach (var segment in segments)
        {
            sb.Append('/').Append(JsonPointer.Escape(segment));
        }

        return sb.ToString();
    }

    private sealed class PatchNode
    {
        public Dictionary<string, PatchNode> Children { get; } = new(StringComparer.Ordinal);

        public bool HasValue { get; set; }

        public JsonElement? Value { get; set; }

        public PatchNode GetOrAdd(string propertyName)
        {
            if (!Children.TryGetValue(propertyName, out var child))
            {
                child = new PatchNode();
                Children.Add(propertyName, child);
            }

            return child;
        }
    }
}
