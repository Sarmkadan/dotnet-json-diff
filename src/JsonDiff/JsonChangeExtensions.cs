using System.Text.Json;

namespace JsonDiff;

/// <summary>
/// Extension methods for <see cref="IReadOnlyList{JsonChange}"/> to simplify working with collections of changes.
/// </summary>
public static class JsonChangeExtensions
{
    /// <summary>
    /// Determines whether the collection contains any changes.
    /// </summary>
    /// <param name="changes">The collection of changes to check.</param>
    /// <returns><c>true</c> if there are any changes; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException">changes is null.</exception>
    public static bool HasChanges(this IReadOnlyList<JsonChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        return changes.Count > 0;
    }

    /// <summary>
    /// Filters the collection to only include changes of the specified kind.
    /// </summary>
    /// <param name="changes">The collection of changes to filter.</param>
    /// <param name="kind">The change kind to filter by.</param>
    /// <returns>An enumerable containing only changes of the specified kind.</returns>
    /// <exception cref="ArgumentNullException">changes is null.</exception>
    public static IEnumerable<JsonChange> OfKind(this IReadOnlyList<JsonChange> changes, ChangeKind kind)
    {
        ArgumentNullException.ThrowIfNull(changes);
        foreach (var change in changes)
        {
            if (change.Kind == kind)
            {
                yield return change;
            }
        }
    }

    /// <summary>
    /// Filters the collection to only include changes whose path equals the specified pointer or lies beneath it.
    /// The prefix is compared as an RFC 6901 pointer, segment by segment: "/a" matches "/a" and "/a/b" but not "/ab".
    /// An empty prefix "" is the whole-document pointer and matches every change.
    /// "/" points to the property with an empty name, so it matches only changes at "/" or "//..." paths, not the root.
    /// A trailing slash is significant: "/a/" points to the empty-named child of "/a", not to "/a".
    /// A null prefix matches no changes.
    /// </summary>
    /// <param name="changes">The collection of changes to filter.</param>
    /// <param name="pointerPrefix">The RFC 6901 JSON Pointer to match (e.g., "/user/roles"); "" matches all changes.</param>
    /// <returns>An enumerable containing only changes at or under the specified pointer.</returns>
    /// <exception cref="ArgumentNullException">changes is null.</exception>
    public static IEnumerable<JsonChange> UnderPath(this IReadOnlyList<JsonChange> changes, string pointerPrefix)
    {
        ArgumentNullException.ThrowIfNull(changes);
        if (pointerPrefix is null)
        {
            yield break;
        }

        if (pointerPrefix.Length == 0)
        {
            foreach (var change in changes)
            {
                yield return change;
            }

            yield break;
        }

        var descendantPrefix = pointerPrefix + '/';
        foreach (var change in changes)
        {
            if (change.Path == pointerPrefix || change.Path.StartsWith(descendantPrefix, StringComparison.Ordinal))
            {
                yield return change;
            }
        }
    }

    /// <summary>
    /// Generates a summary string representation of all changes in the collection.
    /// Each change is rendered on a separate line in the format: "changed {path}: {left} -> {right}".
    /// </summary>
    /// <param name="changes">The collection of changes to summarize.</param>
    /// <returns>A multi-line string with one change per line.</returns>
    /// <exception cref="ArgumentNullException">changes is null.</exception>
    public static string ToSummaryString(this IReadOnlyList<JsonChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        if (changes.Count == 0)
        {
            return string.Empty;
        }

        using var writer = new StringWriter();
        foreach (var change in changes)
        {
            writer.WriteLine(change.ToString());
        }

        return writer.ToString().TrimEnd();
    }
}
