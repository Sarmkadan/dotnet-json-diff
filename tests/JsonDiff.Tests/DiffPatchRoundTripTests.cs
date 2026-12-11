using System.Text.Json.Nodes;
using JsonDiff;
using Xunit;

namespace JsonDiff.Tests;

/// <summary>
/// Core promise check: <c>PatchApplier.Apply(a, ToJsonPatch(Diff(a, b)))</c> must reproduce <c>b</c>.
/// Comparison of the result against <c>b</c> is exact on number text (<c>1</c> is not <c>1.0</c>).
/// </summary>
public class DiffPatchRoundTripTests
{
    private static DiffOptions ExactOptions => new() { NumberComparison = NumberComparison.Exact };

    /// <summary>
    /// Diffs <paramref name="left"/> against <paramref name="right"/>, applies the rendered patch to
    /// <paramref name="left"/>, and asserts the result is exactly <paramref name="right"/>.
    /// </summary>
    private static void AssertRoundTrip(string left, string right, DiffOptions options)
    {
        // Arrange
        var target = JsonNode.Parse(left);

        // Act
        var changes = JsonDiffer.Diff(left, right, options);
        var patch = JsonNode.Parse(JsonPatchFormatter.ToJsonPatch(changes))!;
        var result = PatchApplier.Apply(target, patch);

        // Assert
        var resultJson = result?.ToJsonString() ?? "null";
        Assert.True(JsonDiffer.DeepEquals(resultJson, right, ExactOptions), $"Patched document was {resultJson}");
    }

    /// <summary>
    /// Document pairs whose diff contains only object-path and index-path operations that apply in order.
    /// </summary>
    public static TheoryData<string, string> OrderedDocumentPairs => new()
    {
        { """{"a":{"b":1}}""", """{"a":{"b":1,"c":2}}""" },
        { """{"a":{"b":1,"c":2}}""", """{"a":{"b":1}}""" },
        { """{"a":{"b":{"c":1}}}""", """{"a":{"b":{"c":2}}}""" },
        { """{"a":{"b":{"c":1}},"d":2}""", """{"d":2}""" },
        { """{"x":{"k":1}}""", """{"x":[1,2]}""" },
        { "\"old\"", "\"new\"" },
        { """{"a":1}""", "5" },
        { """{"a/b":1}""", """{"a/b":2}""" },
        { """{"m~n":1}""", """{"m~n":2}""" },
        { """{"":{"":1}}""", """{"":{"":2}}""" },
        { "{}", """{"a/b":true,"m~n":false,"":null}""" },
        { "[1,2]", "[1,2,3,4]" },
        { "[1,2,3,4,5]", "[1,4,5]" },
        { """{"name":"héllo"}""", """{"name":"日本語 🎉"}""" },
        { """{"n":1}""", """{"n":1.0}""" },
        { "1", "1.0" },
        { """{"items":[{"id":1,"v":"a"}]}""", """{"items":[{"id":1,"v":"b"}]}""" },
        { """{"a":null}""", """{"a":0}""" },
        { "[[1],[2]]", "[[1,2],[2]]" },
        { "{}", """{"a":{"b":[]}}""" },
    };

    /// <summary>
    /// Ordered-array and object-path document pairs must round-trip through diff, patch, and exact comparison.
    /// </summary>
    [Theory]
    [MemberData(nameof(OrderedDocumentPairs))]
    public void DiffThenPatch_ReproducesTarget(string left, string right)
    {
        AssertRoundTrip(left, right, ExactOptions);
    }

    /// <summary>
    /// Unordered array comparison reports a reordering as no change, so the patch cannot move elements
    /// and the result keeps the original order. Known limitation: the diff does not describe order.
    /// </summary>
    [Fact(Skip = "Known bug: ArrayComparison.Unordered reports reordered elements as no change, so the patch cannot reorder the array.")]
    public void UnorderedArrayReorder_ThenPatch_ReproducesTarget()
    {
        AssertRoundTrip("[1,2,3]", "[3,1,2]", new DiffOptions { NumberComparison = NumberComparison.Exact, ArrayComparison = ArrayComparison.Unordered });
    }

    /// <summary>
    /// KeyedBy matching treats moved elements as matched, so the diff emits no operation for a pure reorder
    /// and the patched array keeps the original order. Known bug: keyed paths do not describe element order.
    /// </summary>
    [Fact(Skip = "Known bug: ArrayComparison.KeyedBy emits no operation for a pure reorder, so the patched array keeps the original order.")]
    public void KeyedArrayReorder_ThenPatch_ReproducesTarget()
    {
        AssertRoundTrip(
            """[{"id":1,"v":"a"},{"id":2,"v":"b"}]""",
            """[{"id":2,"v":"b"},{"id":1,"v":"a"}]""",
            new DiffOptions
            {
                NumberComparison = NumberComparison.Exact,
                ArrayComparison = ArrayComparison.KeyedBy,
                ArrayKeySelector = "/id",
            });
    }
}
