using System.Text.Json;

namespace JsonDiff;

/// <summary>
/// Computes a semantic diff between two JSON documents. Object property order is
/// irrelevant; only structural and value differences are reported.
/// <para>
/// Duplicate object keys (which JSON permits and <see cref="JsonElement.EnumerateObject"/>
/// surfaces verbatim) are resolved with a last-wins policy, matching the behavior of
/// <see cref="JsonSerializer"/> when deserializing into a dictionary: for each key,
/// only the value of its last occurrence in the object participates in the comparison.
/// This applies to both sides of the diff, so <c>{{"a":1,"a":2}}</c> and <c>{{"a":2}}</c>
/// are considered equal.
/// </para>
/// </summary>
public static class JsonDiffer
{
    /// <summary>
    /// Diffs two raw JSON strings.
    /// </summary>
    /// <param name="left">The left JSON string to compare. Must not be null or empty.</param>
    /// <param name="right">The right JSON string to compare. Must not be null or empty.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <param name="cancellationToken">Token that cancels the comparison. Checked at every node visited.</param>
    /// <returns>A list of changes between the two JSON documents.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="left"/> or <paramref name="right"/> is empty.</exception>
    /// <exception cref="JsonDiffException">Either input is not valid JSON.</exception>
    /// <exception cref="JsonDiffLimitExceededException">Input exceeds configured limits (depth or node count).</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public static IReadOnlyList<JsonChange> Diff(string left, string right, DiffOptions? options = null, CancellationToken cancellationToken = default)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentException.ThrowIfNullOrEmpty(left);
        ArgumentException.ThrowIfNullOrEmpty(right);

        try
        {
            using var l = JsonDocument.Parse(left);
            using var r = JsonDocument.Parse(right);
            return Diff(l.RootElement, r.RootElement, options, cancellationToken);
        }
        catch (JsonException ex)
        {
            throw new JsonDiffException("Either input is not valid JSON.", ex);
        }
    }

    /// <summary>
    /// Diffs two already-parsed <see cref="JsonElement"/> values.
    /// </summary>
    /// <param name="left">The left <see cref="JsonElement"/> to compare.</param>
    /// <param name="right">The right <see cref="JsonElement"/> to compare.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <param name="cancellationToken">Token that cancels the comparison. Checked at every node visited.</param>
    /// <returns>A list of changes between the two JSON documents.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options"/> has a <see cref="DiffOptions.MaxDepth"/>, <see cref="DiffOptions.MaxNodeCount"/>, <see cref="DiffOptions.MaxChanges"/>, or <see cref="DiffOptions.MaxArrayShiftDetectionSize"/> value that is not positive.</exception>
    /// <exception cref="ArgumentException"><paramref name="options"/> is internally inconsistent (see <see cref="DiffOptions.Validate"/>).</exception>
    /// <exception cref="JsonDiffLimitExceededException">Input exceeds configured limits (depth or node count).</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public static IReadOnlyList<JsonChange> Diff(JsonElement left, JsonElement right, DiffOptions? options = null, CancellationToken cancellationToken = default)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        var changes = new ChangeSink(options.MaxChanges);
        int nodeCount = 0;
        Walk(JsonPointer.Root, left, right, options, changes, 0, ref nodeCount, cancellationToken);
        return changes.Changes;
    }

    /// <summary>
    /// Determines whether two JSON strings are deeply equal (semantically equivalent).
    /// Returns <c>true</c> if the documents are identical or differ only in ways that are considered equal
    /// according to the provided options (e.g., numeric tolerance, property case sensitivity). This is a short-circuiting operation that returns at the first difference found.
    /// </summary>
    /// <param name="left">The left JSON string to compare. Must not be null or empty.</param>
    /// <param name="right">The right JSON string to compare. Must not be null or empty.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns><c>true</c> if the documents are semantically equal; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="left"/> or <paramref name="right"/> is empty.</exception>
    /// <exception cref="JsonDiffException">Either input is not valid JSON.</exception>
    /// <exception cref="JsonDiffLimitExceededException">Input exceeds configured limits (depth or node count).</exception>
    public static bool DeepEquals(string left, string right, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentException.ThrowIfNullOrEmpty(left);
        ArgumentException.ThrowIfNullOrEmpty(right);

        try
        {
            using var l = JsonDocument.Parse(left);
            using var r = JsonDocument.Parse(right);
            return DeepEquals(l.RootElement, r.RootElement, options);
        }
        catch (JsonException ex)
        {
            throw new JsonDiffException("Either input is not valid JSON.", ex);
        }
    }

    /// <summary>
    /// Determines whether two already-parsed <see cref="JsonElement"/> values are deeply equal.
    /// Returns <c>true</c> if the elements are identical or differ only in ways that are considered equal
    /// according to the provided options (e.g., numeric tolerance, property case sensitivity). This is a short-circuiting operation that returns at the first difference found.
    /// </summary>
    /// <param name="left">The left <see cref="JsonElement"/> to compare.</param>
    /// <param name="right">The right <see cref="JsonElement"/> to compare.</param>
    /// <param name="options">Optional diff options. Uses <see cref="DiffOptions.Default"/> if null.</param>
    /// <returns><c>true</c> if the elements are semantically equal; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is null.</exception>
    /// <exception cref="JsonDiffLimitExceededException">Input exceeds configured limits (depth or node count).</exception>
    public static bool DeepEquals(JsonElement left, JsonElement right, DiffOptions? options = null)
    {
        options = DiffOptions.Resolve(options);

        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        int nodeCount = 0;
        return WalkAndCompare(JsonPointer.Root, left, right, options, 0, ref nodeCount);
    }

    private static bool WalkAndCompare(JsonPointer path, JsonElement left, JsonElement right, DiffOptions opt, int depth, ref int nodeCount)
    {
        // Check depth limit first
        if (opt.MaxDepth.HasValue && depth >= opt.MaxDepth.Value)
        {
            // Compare subtrees with raw text equality - if different, they're not equal
            return string.Equals(left.GetRawText(), right.GetRawText(), StringComparison.Ordinal);
        }

        // Check node count limit; counted the same way as Walk so Diff and DeepEquals agree.
        nodeCount++;
        if (opt.MaxNodeCount.HasValue && nodeCount > opt.MaxNodeCount.Value)
        {
            throw new JsonDiffLimitExceededException(
                $"JSON document exceeds maximum node count limit of {opt.MaxNodeCount.Value} nodes at path '{path.ToPointerString()}'.",
                path.ToPointerString());
        }

        // Different JSON kinds at the same path -> not equal
        if (left.ValueKind != right.ValueKind)
        {
            return false;
        }

        switch (left.ValueKind)
        {
            case JsonValueKind.Object:
                return CompareObjects(path, left, right, opt, depth, ref nodeCount);
            case JsonValueKind.Array:
                return CompareArrays(path, left, right, opt, depth, ref nodeCount);
            default:
                return ScalarEquals(left, right, opt);
        }
    }

    private static bool CompareObjects(JsonPointer path, JsonElement left, JsonElement right, DiffOptions opt, int depth, ref int nodeCount)
    {
        var comparer = opt.IgnorePropertyCase
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

        // Last-wins on duplicate keys, matching JsonSerializer's dictionary behavior.
        var leftProps = CollectProperties(left, comparer);
        var rightProps = CollectProperties(right, comparer);

        foreach (var (name, lv) in leftProps)
        {
            var childPath = path.Append(name);
            if (rightProps.TryGetValue(name, out var rv))
            {
                if (!WalkAndCompare(childPath, lv, rv, opt, depth + 1, ref nodeCount))
                {
                    return false;
                }
            }
            else
            {
                // Property exists in left but not in right
                return false;
            }
        }

        foreach (var name in rightProps.Keys)
        {
            if (!leftProps.ContainsKey(name))
            {
                // Property exists in right but not in left
                return false;
            }
        }

        return true;
    }

    private static bool CompareArrays(JsonPointer path, JsonElement left, JsonElement right, DiffOptions opt, int depth, ref int nodeCount)
    {
        if (left.GetArrayLength() != right.GetArrayLength())
        {
            return false;
        }

        var l = ToElementArray(left);
        var r = ToElementArray(right);

        for (var i = 0; i < l.Length; i++)
        {
            var childPath = path.Append(i.ToString());
            if (!WalkAndCompare(childPath, l[i], r[i], opt, depth + 1, ref nodeCount))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Materializes the elements of a JSON array into a pre-sized array in a single pass.
    /// </summary>
    private static JsonElement[] ToElementArray(JsonElement array)
    {
        var items = new JsonElement[array.GetArrayLength()];
        var i = 0;
        foreach (var item in array.EnumerateArray())
        {
            items[i++] = item;
        }

        return items;
    }

    /// <summary>
    /// Collects changes in emission order and enforces <see cref="DiffOptions.MaxChanges"/>.
    /// </summary>
    private sealed class ChangeSink(int? maxChanges)
    {
        private readonly List<JsonChange> _changes = new();

        public IReadOnlyList<JsonChange> Changes => _changes;

        public void Add(JsonChange change)
        {
            if (maxChanges.HasValue && _changes.Count >= maxChanges.Value)
            {
                throw new JsonDiffLimitExceededException(
                    $"JSON diff exceeds maximum change count limit of {maxChanges.Value} changes at path '{change.Path}'.",
                    change.Path);
            }

            _changes.Add(change);
        }
    }

    private static void Walk(JsonPointer path, JsonElement left, JsonElement right, DiffOptions opt, ChangeSink sink, int depth, ref int nodeCount, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        // Check depth limit first
        if (opt.MaxDepth.HasValue && depth >= opt.MaxDepth.Value)
        {
            // Compare subtrees with raw text equality
            if (!string.Equals(left.GetRawText(), right.GetRawText(), StringComparison.Ordinal))
            {
                sink.Add(new JsonChange(ChangeKind.Changed, path.ToPointerString(), left.Clone(), right.Clone()));
            }
            return;
        }

        // Check node count limit
        nodeCount++;
        if (opt.MaxNodeCount.HasValue && nodeCount > opt.MaxNodeCount.Value)
        {
            throw new JsonDiffLimitExceededException(
                $"JSON document exceeds maximum node count limit of {opt.MaxNodeCount.Value} nodes at path '{path.ToPointerString()}'.",
                path.ToPointerString());
        }

        // Different JSON kinds at the same path -> a changed value, no descent.
        if (left.ValueKind != right.ValueKind)
        {
            sink.Add(new JsonChange(ChangeKind.Changed, path.ToPointerString(), left.Clone(), right.Clone()));
            return;
        }

        switch (left.ValueKind)
        {
            case JsonValueKind.Object:
                WalkObject(path, left, right, opt, sink, depth, ref nodeCount, ct);
                break;
            case JsonValueKind.Array:
                WalkArray(path, left, right, opt, sink, depth, ref nodeCount, ct);
                break;
            default:
                if (!ScalarEquals(left, right, opt))
                    sink.Add(new JsonChange(ChangeKind.Changed, path.ToPointerString(), left.Clone(), right.Clone()));
                break;
        }
    }

    private static void WalkObject(JsonPointer path, JsonElement left, JsonElement right, DiffOptions opt, ChangeSink sink, int depth, ref int nodeCount, CancellationToken ct)
    {
        var comparer = opt.IgnorePropertyCase
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

        // Last-wins on duplicate keys, matching JsonSerializer's dictionary behavior.
        var leftProps = CollectProperties(left, comparer);
        var rightProps = CollectProperties(right, comparer);

        foreach (var (name, lv) in leftProps)
        {
            var childPath = path.Append(name);
            if (rightProps.TryGetValue(name, out var rv))
                Walk(childPath, lv, rv, opt, sink, depth + 1, ref nodeCount, ct);
            else
                sink.Add(new JsonChange(ChangeKind.Removed, childPath.ToPointerString(), lv.Clone(), null));
        }

        foreach (var (name, rv) in rightProps)
        {
            if (leftProps.ContainsKey(name))
                continue;
            sink.Add(new JsonChange(ChangeKind.Added, path.Append(name).ToPointerString(), null, rv.Clone()));
        }
    }

    /// <summary>
    /// Flattens an object's properties into a dictionary using a last-wins policy for
    /// duplicate keys: when the same name occurs more than once, the value of the last
    /// occurrence replaces earlier ones, mirroring <see cref="JsonSerializer"/>. Insertion order of first occurrences is preserved.
    /// </summary>
    private static Dictionary<string, JsonElement> CollectProperties(JsonElement obj, StringComparer comparer)
    {
        var props = new Dictionary<string, JsonElement>(comparer);
        foreach (var p in obj.EnumerateObject())
        {
            // Indexer assignment is a single lookup: it keeps the first occurrence's position and replaces its value.
            props[p.Name] = p.Value;
        }
        return props;
    }

    private static void WalkArray(JsonPointer path, JsonElement left, JsonElement right, DiffOptions opt, ChangeSink sink, int depth, ref int nodeCount, CancellationToken ct)
    {
        var l = ToElementArray(left);
        var r = ToElementArray(right);

        // Handle array shift detection when enabled, arrays have different lengths, and the longer
        // array is within MaxArrayShiftDetectionSize (null = unlimited). Larger arrays use positional diffing.
        if (opt.DetectArrayShifts && l.Length != r.Length
            && (opt.MaxArrayShiftDetectionSize is not int maxSize || Math.Max(l.Length, r.Length) <= maxSize))
        {
            HandleArrayShifts(path, l, r, opt, sink, depth, ref nodeCount, ct);
            return;
        }

        switch (opt.ArrayComparison)
        {
            case ArrayComparison.Ordered:
                WalkArrayOrdered(path, l, r, opt, sink, depth, ref nodeCount, ct);
                break;
            case ArrayComparison.Unordered:
                WalkArrayUnordered(path, l, r, opt, sink, depth, ref nodeCount, ct);
                break;
            case ArrayComparison.KeyedBy:
                WalkArrayKeyed(path, l, r, opt, sink, depth, ref nodeCount, ct);
                break;
        }
    }

    private static void WalkArrayOrdered(JsonPointer path, JsonElement[] l, JsonElement[] r, DiffOptions opt, ChangeSink sink, int depth, ref int nodeCount, CancellationToken ct)
    {
        var common = Math.Min(l.Length, r.Length);

        for (var i = 0; i < common; i++)
            Walk(path.Append(i.ToString()), l[i], r[i], opt, sink, depth + 1, ref nodeCount, ct);

        // Removed in descending index order so sequential RFC 6902 "remove" ops keep later indices valid.
        for (var i = l.Length - 1; i >= common; i--)
            sink.Add(new JsonChange(ChangeKind.Removed, path.Append(i.ToString()).ToPointerString(), l[i].Clone(), null));

        for (var i = common; i < r.Length; i++)
            sink.Add(new JsonChange(ChangeKind.Added, path.Append(i.ToString()).ToPointerString(), null, r[i].Clone()));
    }

    private static void WalkArrayUnordered(JsonPointer path, JsonElement[] l, JsonElement[] r, DiffOptions opt, ChangeSink sink, int depth, ref int nodeCount, CancellationToken ct)
    {
        // For unordered comparison, we need to match elements by deep equality
        // We'll use a multiset approach: match elements from left to right, report unmatched as removed/added.
        // Removed paths are indices into the left array; Added paths are indices into the right array.

        // First pass: find matching elements (deep equality)
        var matchedLeftIndices = new bool[l.Length];
        var matchedRightIndices = new bool[r.Length];

        for (int i = 0; i < l.Length; i++)
        {
            ct.ThrowIfCancellationRequested();

            for (int j = 0; j < r.Length; j++)
            {
                // Probe on a copy so failed candidate comparisons do not count toward MaxNodeCount.
                var probeCount = nodeCount;
                if (!matchedRightIndices[j] && WalkAndCompare(path, l[i], r[j], opt, depth + 1, ref probeCount))
                {
                    matchedLeftIndices[i] = true;
                    matchedRightIndices[j] = true;

                    // A matched element is traversed as part of the diff, so it counts toward MaxNodeCount.
                    nodeCount += CountNodes(l[i]);
                    if (opt.MaxNodeCount.HasValue && nodeCount > opt.MaxNodeCount.Value)
                    {
                        throw new JsonDiffLimitExceededException(
                            $"JSON document exceeds maximum node count limit of {opt.MaxNodeCount.Value} nodes at path '{path.ToPointerString()}'.",
                            path.ToPointerString());
                    }

                    break;
                }
            }
        }

        // Report removed elements (in left but not matched in right)
        for (int i = 0; i < l.Length; i++)
        {
            if (!matchedLeftIndices[i])
            {
                sink.Add(new JsonChange(ChangeKind.Removed, path.Append(i.ToString()).ToPointerString(), l[i].Clone(), null));
            }
        }

        // Report added elements (in right but not matched in left)
        for (int j = 0; j < r.Length; j++)
        {
            if (!matchedRightIndices[j])
            {
                sink.Add(new JsonChange(ChangeKind.Added, path.Append(j.ToString()).ToPointerString(), null, r[j].Clone()));
            }
        }
    }

    /// <summary>
    /// Counts <paramref name="element"/> and all of its descendants, mirroring how <see cref="Walk"/> counts nodes.
    /// </summary>
    private static int CountNodes(JsonElement element)
    {
        var count = 1;
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var p in element.EnumerateObject())
                    count += CountNodes(p.Value);
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                    count += CountNodes(item);
                break;
        }

        return count;
    }

    /// <summary>
    /// Diffs arrays matched by the key that <see cref="DiffOptions.ArrayKeySelector"/> reads from each object element.
    /// </summary>
    /// <remarks>
    /// An element has a key when the selector resolves to a string or number. Matching rule: the first occurrence
    /// of each key on the left is paired with the first occurrence of the same key on the right, and the pair is
    /// diffed with the left index as the path. Every other element is reported whole, at its own index:
    /// left elements that are unkeyed, repeat an earlier left key, or have no right partner are Removed at their
    /// left index; right elements that are unkeyed, repeat an earlier right key, or have no left partner are Added
    /// at their right index. Removed changes are emitted in descending index order and Added in ascending order.
    /// </remarks>
    private static void WalkArrayKeyed(JsonPointer path, JsonElement[] l, JsonElement[] r, DiffOptions opt, ChangeSink sink, int depth, ref int nodeCount, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(opt.ArrayKeySelector))
        {
            // Fall back to ordered comparison if no key selector is provided
            WalkArrayOrdered(path, l, r, opt, sink, depth, ref nodeCount, ct);
            return;
        }

        // Keys are read once per element; the index into l/r is the element's position in its array.
        var leftKeys = ExtractKeys(l, opt.ArrayKeySelector);
        var rightKeys = ExtractKeys(r, opt.ArrayKeySelector);
        var leftFirst = IndexFirstOccurrences(leftKeys);
        var rightFirst = IndexFirstOccurrences(rightKeys);

        // Left elements that are not a matched first occurrence; collected ascending, reported descending.
        var removed = new List<int>();
        for (var i = 0; i < l.Length; i++)
        {
            if (leftKeys[i] is { } key && leftFirst[key] == i && rightFirst.TryGetValue(key, out var j))
            {
                Walk(path.Append(i.ToString()), l[i], r[j], opt, sink, depth + 1, ref nodeCount, ct);
            }
            else
            {
                removed.Add(i);
            }
        }

        // Descending index order so sequential RFC 6902 "remove" ops keep later indices valid (as in WalkArrayOrdered).
        for (var k = removed.Count - 1; k >= 0; k--)
        {
            var i = removed[k];
            sink.Add(new JsonChange(ChangeKind.Removed, path.Append(i.ToString()).ToPointerString(), l[i].Clone(), null));
        }

        // Right elements that are not a matched first occurrence, reported at their index in r.
        for (var j = 0; j < r.Length; j++)
        {
            if (rightKeys[j] is { } key && rightFirst[key] == j && leftFirst.ContainsKey(key))
            {
                continue;
            }

            sink.Add(new JsonChange(ChangeKind.Added, path.Append(j.ToString()).ToPointerString(), null, r[j].Clone()));
        }
    }

    private static string?[] ExtractKeys(JsonElement[] elements, string keySelector)
    {
        var keys = new string?[elements.Length];
        // The selector is parsed once, on the first object element, so a malformed selector fails exactly where it did before.
        IReadOnlyList<string>? segments = null;
        for (var i = 0; i < elements.Length; i++)
        {
            if (elements[i].ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            segments ??= JsonPointer.Parse(keySelector).Segments;
            if (TryGetKey(elements[i], segments, out var key, out _))
            {
                keys[i] = key;
            }
        }

        return keys;
    }

    private static Dictionary<string, int> IndexFirstOccurrences(string?[] keys)
    {
        var first = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < keys.Length; i++)
        {
            if (keys[i] is { } key)
            {
                first.TryAdd(key, i);
            }
        }

        return first;
    }

    private static bool TryGetKey(JsonElement element, IReadOnlyList<string> segments, out string? key, out JsonElement value)
    {
        key = null;
        value = element;

        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        // Segments come from the shared RFC 6901 parser, so selectors escape keys exactly like emitted paths do.
        JsonElement current = element;
        foreach (var segment in segments)
        {
            if (current.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (!current.TryGetProperty(segment, out var prop))
            {
                return false;
            }

            current = prop;
        }

        // The final value is the key
        if (current.ValueKind == JsonValueKind.String)
        {
            key = current.GetString();
            return true;
        }

        if (current.ValueKind == JsonValueKind.Number)
        {
            key = current.GetRawText();
            return true;
        }

        return false;
    }

    private static void HandleArrayShifts(JsonPointer path, JsonElement[] l, JsonElement[] r, DiffOptions opt, ChangeSink sink, int depth, ref int nodeCount, CancellationToken ct)
    {
        var shorter = l.Length < r.Length ? l : r;
        var longer = l.Length < r.Length ? r : l;
        var isAdded = l.Length < r.Length; // true if right is longer (added elements), false if left is longer (removed elements)

        // Reports the extra elements of the longer array in [start, end) as Added or Removed.
        // Added run ascending; Removed run descending so sequential RFC 6902 "remove" ops stay index-valid.
        void ReportRun(int start, int end)
        {
            if (isAdded)
            {
                for (var i = start; i < end; i++)
                    sink.Add(new JsonChange(ChangeKind.Added, path.Append(i.ToString()).ToPointerString(), null, longer[i].Clone()));
            }
            else
            {
                for (var i = end - 1; i >= start; i--)
                    sink.Add(new JsonChange(ChangeKind.Removed, path.Append(i.ToString()).ToPointerString(), longer[i].Clone(), null));
            }
        }

        // Shorter array is a prefix of the longer one: only the trailing extras differ.
        if (TailAligned(shorter, longer, 0, 0, opt))
        {
            ReportRun(shorter.Length, longer.Length);
            return;
        }

        // Shorter array is a suffix of the longer one: only the leading extras differ.
        var offset = longer.Length - shorter.Length;
        if (TailAligned(shorter, longer, 0, offset, opt))
        {
            ReportRun(0, offset);
            return;
        }

        // A single contiguous run was inserted or removed in the middle. Anchor on the longest common
        // prefix and back off until the remainder of the shorter array lines up with the longer one.
        var anchor = 0;
        while (anchor < shorter.Length && ElementsEqual(shorter[anchor], longer[anchor], opt))
            anchor++;

        for (var start = anchor; start >= 0; start--)
        {
            if (TailAligned(shorter, longer, start, offset, opt))
            {
                ReportRun(start, start + offset);
                return;
            }
        }

        // Not a simple shift - fall back to index-by-index comparison
        var common = Math.Min(l.Length, r.Length);
        for (var i = 0; i < common; i++)
            Walk(path.Append(i.ToString()), l[i], r[i], opt, sink, depth + 1, ref nodeCount, ct);

        for (var i = l.Length - 1; i >= common; i--)
            sink.Add(new JsonChange(ChangeKind.Removed, path.Append(i.ToString()).ToPointerString(), l[i].Clone(), null));

        for (var i = common; i < r.Length; i++)
            sink.Add(new JsonChange(ChangeKind.Added, path.Append(i.ToString()).ToPointerString(), null, r[i].Clone()));
    }

    /// <summary>
    /// Checks whether <paramref name="shorter"/> from index <paramref name="start"/> onward equals
    /// <paramref name="longer"/> displaced by <paramref name="shift"/> positions.
    /// </summary>
    private static bool TailAligned(JsonElement[] shorter, JsonElement[] longer, int start, int shift, DiffOptions opt)
    {
        for (var i = start; i < shorter.Length; i++)
        {
            if (!ElementsEqual(shorter[i], longer[i + shift], opt))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Compares two array elements for shift detection using the same semantics as the rest of the diff,
    /// so property order, duplicate-key resolution and numeric tolerance apply inside nested values.
    /// </summary>
    private static bool ElementsEqual(JsonElement a, JsonElement b, DiffOptions opt) =>
        a.ValueKind == b.ValueKind && a.ValueKind switch
        {
            JsonValueKind.Object or JsonValueKind.Array => DeepEquals(a, b, opt),
            _ => ScalarEquals(a, b, opt),
        };

    private static bool ScalarEquals(JsonElement left, JsonElement right, DiffOptions opt)
    {
        switch (left.ValueKind)
        {
            case JsonValueKind.Null:
            case JsonValueKind.True:
            case JsonValueKind.False:
                return true; // same ValueKind already guaranteed by caller
            case JsonValueKind.String:
                return right.ValueEquals(left.GetString());
            case JsonValueKind.Number:
                return NumbersEqual(left, right, opt);
            default:
                return string.Equals(left.GetRawText(), right.GetRawText(), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Compares two JSON number elements according to the configured number-comparison strategy.
    /// In semantic mode, values are compared as <see cref="decimal"/> when both parse (so
    /// <c>1</c> == <c>1.0</c>, <c>100</c> == <c>1e2</c>, <c>0</c> == <c>-0</c>, and 28+ digit
    /// decimals keep full precision instead of being rounded through <see cref="double"/>).
    /// Values outside the decimal range fall back to <see cref="double"/>; however, if both
    /// values are infinite or NaN (where distinct lexical forms like <c>1e400</c> and <c>1e401</c>
    /// both become <see cref="double.PositiveInfinity"/>), the comparison falls back to ordinal
    /// raw-text comparison to preserve lexical distinction. If both parse as decimal but the
    /// decimal values are equal while the raw text differs (e.g. underflow to zero), the
    /// comparison also falls back to double and then raw-text comparison.
    /// </summary>
    private static bool NumbersEqual(JsonElement left, JsonElement right, DiffOptions opt)
    {
        var leftRaw = left.GetRawText();
        var rightRaw = right.GetRawText();

        if (!opt.NumericTolerance || opt.NumberComparison == NumberComparison.Exact)
            return string.Equals(leftRaw, rightRaw, StringComparison.Ordinal);

        // Try decimal first - preserves full precision for values within decimal range
        var leftDecimalParsed = decimal.TryParse(leftRaw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ld);
        var rightDecimalParsed = decimal.TryParse(rightRaw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var rd);

        if (leftDecimalParsed && rightDecimalParsed)
        {
            if (ld != rd)
                return false;

            // Both parsed to the same decimal value. If the raw text differs, they might be
            // distinct values that underflowed/overflowed to the same decimal (e.g. 4.94e-324 vs 0).
            // Fall back to double comparison to distinguish them.
            if (!string.Equals(leftRaw, rightRaw, StringComparison.Ordinal))
            {
                if (left.TryGetDouble(out var lf) && right.TryGetDouble(out var rf))
                {
                    // If both are infinite or NaN, distinct lexical forms would collapse to the
                    // same double value. Fall back to raw-text comparison to preserve distinction.
                    if (double.IsInfinity(lf) || double.IsInfinity(rf) || double.IsNaN(lf) || double.IsNaN(rf))
                    {
                        return string.Equals(leftRaw, rightRaw, StringComparison.Ordinal);
                    }
                    return lf.Equals(rf);
                }
                return string.Equals(leftRaw, rightRaw, StringComparison.Ordinal);
            }
            return true;
        }

        // Fall back to double for values outside decimal range
        if (left.TryGetDouble(out var lf2) && right.TryGetDouble(out var rf2))
        {
            // If both are infinite or NaN, distinct lexical forms (e.g. 1e400 vs 1e401)
            // would collapse to the same double value. Fall back to raw-text comparison
            // to preserve the distinction.
            if (double.IsInfinity(lf2) || double.IsInfinity(rf2) || double.IsNaN(lf2) || double.IsNaN(rf2))
            {
                return string.Equals(leftRaw, rightRaw, StringComparison.Ordinal);
            }
            return lf2.Equals(rf2);
        }

        return string.Equals(leftRaw, rightRaw, StringComparison.Ordinal);
    }
}
