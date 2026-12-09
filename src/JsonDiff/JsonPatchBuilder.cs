using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace JsonDiff;

/// <summary>
/// A fluent builder for RFC 6902 JSON Patch documents. Each method appends one operation;
/// <see cref="Build"/> renders the accumulated operations as a <see cref="JsonArray"/> that
/// <see cref="PatchApplier"/> can apply.
/// </summary>
/// <remarks>
/// Paths and <c>from</c> locations are RFC 6901 JSON Pointers and are validated when added.
/// Values are deep-cloned on insertion and again on <see cref="Build"/>, so the caller's nodes are
/// never re-parented and the builder can be reused to produce several independent patches.
/// </remarks>
public sealed class JsonPatchBuilder
{
    private readonly List<Operation> _operations = new();

    /// <summary>Gets the number of operations currently queued in the builder.</summary>
    public int Count => _operations.Count;

    /// <summary>
    /// Appends an <c>add</c> operation: inserts <paramref name="value"/> at <paramref name="path"/>
    /// (or sets the object member / inserts the array element at that location).
    /// </summary>
    /// <param name="path">The RFC 6901 JSON Pointer of the target location.</param>
    /// <param name="value">The value to add. <c>null</c> adds a JSON null.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is <c>null</c>.</exception>
    /// <exception cref="JsonDiffException">Thrown when <paramref name="path"/> is not a valid JSON Pointer.</exception>
    public JsonPatchBuilder Add(string path, JsonNode? value)
        => Append(new Operation(OpAdd, ValidatePointer(path), null, value));

    /// <summary>
    /// Appends a <c>remove</c> operation that deletes the value at <paramref name="path"/>.
    /// </summary>
    /// <param name="path">The RFC 6901 JSON Pointer of the value to remove.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is <c>null</c>.</exception>
    /// <exception cref="JsonDiffException">Thrown when <paramref name="path"/> is not a valid JSON Pointer.</exception>
    public JsonPatchBuilder Remove(string path)
        => Append(new Operation(OpRemove, ValidatePointer(path), null, null));

    /// <summary>
    /// Appends a <c>replace</c> operation that overwrites the value at <paramref name="path"/>.
    /// </summary>
    /// <param name="path">The RFC 6901 JSON Pointer of the value to replace; it must already exist.</param>
    /// <param name="value">The new value. <c>null</c> replaces with a JSON null.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is <c>null</c>.</exception>
    /// <exception cref="JsonDiffException">Thrown when <paramref name="path"/> is not a valid JSON Pointer.</exception>
    public JsonPatchBuilder Replace(string path, JsonNode? value)
        => Append(new Operation(OpReplace, ValidatePointer(path), null, value));

    /// <summary>
    /// Appends a <c>move</c> operation that removes the value at <paramref name="from"/> and adds it at <paramref name="path"/>.
    /// </summary>
    /// <param name="from">The RFC 6901 JSON Pointer of the source location.</param>
    /// <param name="path">The RFC 6901 JSON Pointer of the destination location.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="from"/> or <paramref name="path"/> is <c>null</c>.</exception>
    /// <exception cref="JsonDiffException">Thrown when either pointer is not a valid JSON Pointer.</exception>
    public JsonPatchBuilder Move(string from, string path)
        => Append(new Operation(OpMove, ValidatePointer(path), ValidatePointer(from), null));

    /// <summary>
    /// Appends a <c>copy</c> operation that duplicates the value at <paramref name="from"/> to <paramref name="path"/>.
    /// </summary>
    /// <param name="from">The RFC 6901 JSON Pointer of the source location.</param>
    /// <param name="path">The RFC 6901 JSON Pointer of the destination location.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="from"/> or <paramref name="path"/> is <c>null</c>.</exception>
    /// <exception cref="JsonDiffException">Thrown when either pointer is not a valid JSON Pointer.</exception>
    public JsonPatchBuilder Copy(string from, string path)
        => Append(new Operation(OpCopy, ValidatePointer(path), ValidatePointer(from), null));

    /// <summary>
    /// Appends a <c>test</c> operation. When applied, the patch fails unless the value at <paramref name="path"/>
    /// equals <paramref name="value"/>.
    /// </summary>
    /// <param name="path">The RFC 6901 JSON Pointer of the value to compare.</param>
    /// <param name="value">The expected value.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is <c>null</c>.</exception>
    /// <exception cref="JsonDiffException">Thrown when <paramref name="path"/> is not a valid JSON Pointer.</exception>
    public JsonPatchBuilder Test(string path, JsonNode? value)
        => Append(new Operation(OpTest, ValidatePointer(path), null, value));

    /// <summary>
    /// Renders the queued operations as an RFC 6902 patch document. The returned tree is freshly allocated
    /// and independent of the builder, so it may be mutated or applied without affecting later builds.
    /// </summary>
    /// <returns>A <see cref="JsonArray"/> of operation objects, in the order they were added.</returns>
    public JsonArray Build()
    {
        var patch = new JsonArray();

        foreach (var op in _operations)
        {
            var node = new JsonObject
            {
                ["op"] = op.Name,
                ["path"] = op.Path,
            };

            if (op.From is not null)
            {
                node["from"] = op.From;
            }

            if (op.Name is OpAdd or OpReplace or OpTest)
            {
                node["value"] = op.Value?.DeepClone();
            }

            patch.Add(node);
        }

        return patch;
    }

    private const string OpAdd = "add";
    private const string OpRemove = "remove";
    private const string OpReplace = "replace";
    private const string OpMove = "move";
    private const string OpCopy = "copy";
    private const string OpTest = "test";

    private JsonPatchBuilder Append(Operation operation)
    {
        _operations.Add(operation with { Value = operation.Value?.DeepClone() });
        return this;
    }

    private static string ValidatePointer(string pointer)
    {
        ArgumentNullException.ThrowIfNull(pointer);
        _ = JsonPointer.Parse(pointer);
        return pointer;
    }

    private sealed record Operation(string Name, string Path, string? From, JsonNode? Value);
}
