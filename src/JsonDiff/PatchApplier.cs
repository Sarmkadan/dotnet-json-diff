using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json.Nodes;

namespace JsonDiff;

/// <summary>
/// Applies an RFC 6902 JSON Patch document to a <see cref="JsonNode"/> tree.
/// </summary>
/// <remarks>
/// The target is never modified; the patch is applied to a deep clone and that result is returned.
/// Operations run in order, and the first failing operation throws, so no partial result is returned.
/// </remarks>
public static class PatchApplier
{
    /// <summary>
    /// Applies <paramref name="patch"/> to a deep clone of <paramref name="target"/>.
    /// </summary>
    /// <param name="target">The document to patch. It is not modified.</param>
    /// <param name="patch">A JSON array of RFC 6902 operation objects.</param>
    /// <returns>The patched document. This is <c>null</c> only when the patch sets the root to JSON null.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="patch"/> is <c>null</c>.</exception>
    /// <exception cref="JsonDiffException">Thrown when the patch is malformed or an operation cannot be applied.</exception>
    public static JsonNode? Apply(JsonNode? target, JsonNode patch)
    {
        ArgumentNullException.ThrowIfNull(patch);

        if (patch is not JsonArray operations)
        {
            throw new JsonDiffException("A JSON Patch document must be a JSON array.", (string?)null);
        }

        JsonNode? root = target?.DeepClone();

        foreach (var entry in operations)
        {
            if (entry is not JsonObject op)
            {
                throw new JsonDiffException("Each JSON Patch operation must be a JSON object.", (string?)null);
            }

            root = ApplyOne(root, op);
        }

        return root;
    }

    private static JsonNode? ApplyOne(JsonNode? root, JsonObject op)
    {
        var name = ReadString(op, "op");
        var path = ReadString(op, "path");

        switch (name)
        {
            case "add":
                return Add(root, path, ReadValue(op), path);

            case "remove":
                return Remove(root, path);

            case "replace":
                return Replace(root, path, ReadValue(op));

            case "move":
            {
                var from = ReadString(op, "from");
                if (from.Length == 0)
                {
                    throw new JsonDiffException("A move operation cannot take the document root as its source.", path);
                }

                if (path.StartsWith(from + "/", StringComparison.Ordinal))
                {
                    throw new JsonDiffException("A move operation cannot target one of its own children.", path);
                }

                if (path == from)
                {
                    // RFC 6902 4.4: moving a location onto itself is a no-op, but the source must still exist.
                    Resolve(root, from, path);
                    return root;
                }

                var moved = Resolve(root, from, path)?.DeepClone();
                root = Remove(root, from);
                return Add(root, path, moved, path);
            }

            case "copy":
            {
                var from = ReadString(op, "from");
                var copied = Resolve(root, from, path)?.DeepClone();
                return Add(root, path, copied, path);
            }

            case "test":
            {
                var expected = ReadValue(op);
                var actual = Resolve(root, path, path);
                if (!JsonNode.DeepEquals(actual, expected))
                {
                    throw new JsonDiffException("The test operation failed: value does not match.", path);
                }

                return root;
            }

            default:
                throw new JsonDiffException($"Unsupported JSON Patch operation '{name}'.", path);
        }
    }

    private static JsonNode? Resolve(JsonNode? root, string pointer, string errorPath)
    {
        JsonNode? current = root;
        foreach (var token in Tokens(pointer))
        {
            current = current switch
            {
                JsonObject obj when obj.ContainsKey(token) => obj[token],
                JsonArray arr when TryIndex(token, arr.Count - 1, out var i) => arr[i],
                _ => throw new JsonDiffException($"Path '{pointer}' does not exist.", errorPath),
            };
        }

        return current;
    }

    private static JsonNode? Add(JsonNode? root, string pointer, JsonNode? value, string errorPath)
    {
        var tokens = Tokens(pointer);
        if (tokens.Count == 0)
        {
            return value;
        }

        var parent = Resolve(root, ParentPointer(pointer), errorPath);
        var last = tokens[^1];

        switch (parent)
        {
            case JsonObject obj:
                obj[last] = value;
                break;

            case JsonArray arr when last == "-":
                arr.Add(value);
                break;

            case JsonArray arr when TryIndex(last, arr.Count, out var index):
                arr.Insert(index, value);
                break;

            default:
                throw new JsonDiffException($"Cannot add at '{pointer}': target does not exist or is not a container.", errorPath);
        }

        return root;
    }

    private static JsonNode? Replace(JsonNode? root, string pointer, JsonNode? value)
    {
        var tokens = Tokens(pointer);
        if (tokens.Count == 0)
        {
            return value;
        }

        var parent = Resolve(root, ParentPointer(pointer), pointer);
        var last = tokens[^1];

        switch (parent)
        {
            case JsonObject obj when obj.ContainsKey(last):
                obj[last] = value;
                break;

            case JsonArray arr when TryIndex(last, arr.Count - 1, out var index):
                arr[index] = value;
                break;

            default:
                throw new JsonDiffException($"Cannot replace '{pointer}': path does not exist.", pointer);
        }

        return root;
    }

    private static JsonNode? Remove(JsonNode? root, string pointer)
    {
        var tokens = Tokens(pointer);
        if (tokens.Count == 0)
        {
            return null;
        }

        var parent = Resolve(root, ParentPointer(pointer), pointer);
        var last = tokens[^1];

        switch (parent)
        {
            case JsonObject obj when obj.ContainsKey(last):
                obj.Remove(last);
                break;

            case JsonArray arr when TryIndex(last, arr.Count - 1, out var index):
                arr.RemoveAt(index);
                break;

            default:
                throw new JsonDiffException($"Cannot remove '{pointer}': path does not exist.", pointer);
        }

        return root;
    }

    private static IReadOnlyList<string> Tokens(string pointer) => JsonPointer.Parse(pointer).Segments;

    private static string ParentPointer(string pointer)
    {
        var lastSlash = pointer.LastIndexOf('/');
        return pointer[..lastSlash];
    }

    private static bool TryIndex(string token, int max, out int index)
    {
        index = -1;

        // RFC 6901: array indices are digits only, with no leading zeros (except "0").
        if (token.Length == 0 || (token.Length > 1 && token[0] == '0'))
        {
            return false;
        }

        foreach (var c in token)
        {
            if (c < '0' || c > '9')
            {
                return false;
            }
        }

        if (!int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out index))
        {
            index = -1;
            return false;
        }

        return index <= max;
    }

    private static string ReadString(JsonObject op, string member)
    {
        if (op[member] is JsonValue value && value.TryGetValue<string>(out var s))
        {
            return s;
        }

        throw new JsonDiffException($"JSON Patch operation is missing a string '{member}' member.", (string?)null);
    }

    private static JsonNode? ReadValue(JsonObject op)
    {
        if (!op.ContainsKey("value"))
        {
            throw new JsonDiffException("JSON Patch operation is missing a 'value' member.", (string?)null);
        }

        return op["value"]?.DeepClone();
    }
}
