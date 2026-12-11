using System.Text.Json;
using JsonDiff;
using Xunit;

namespace JsonDiff.Tests;

/// <summary>
/// Tests limit boundaries and option validation for <see cref="JsonDiffer"/>.
/// </summary>
public class DiffLimitBehaviorTests
{
    [Fact]
    public void Diff_MoreChangesThanConfiguredLimit_ThrowsLimitExceededException()
    {
        const string left = "{\"a\":1,\"b\":2,\"c\":3}";
        const string right = "{\"a\":4,\"b\":5,\"c\":6}";
        var options = new DiffOptions { MaxChanges = 2, MaxNodeCount = 1 };

        Assert.Throws<JsonDiffLimitExceededException>(() => JsonDiffer.Diff(left, right, options));
    }

    [Fact]
    public void Diff_ChangesEqualToMaxChanges_DoesNotThrow()
    {
        const string left = "{\"a\":1,\"b\":2,\"c\":3}";
        const string right = "{\"a\":4,\"b\":5,\"c\":6}";
        var options = new DiffOptions { MaxChanges = 3 };

        var changes = JsonDiffer.Diff(left, right, options);

        Assert.Equal(3, changes.Count);
        Assert.Equal(new[] { "/a", "/b", "/c" }, changes.Select(c => c.Path));
    }

    [Fact]
    public void Diff_ChangesExceedMaxChanges_ThrowsWithPathOfOffendingChange()
    {
        const string left = "{\"a\":1,\"b\":2,\"c\":3}";
        const string right = "{\"a\":4,\"b\":5,\"c\":6}";
        var options = new DiffOptions { MaxChanges = 2 };

        var exception = Assert.Throws<JsonDiffLimitExceededException>(
            () => JsonDiffer.Diff(left, right, options));

        Assert.Equal("/c", exception.Path);
        Assert.Contains("maximum change count limit of 2", exception.Message);
    }

    [Fact]
    public void DeepEquals_ChangesExceedMaxChanges_ReturnsFalseWithoutThrowing()
    {
        const string left = "{\"a\":1,\"b\":2,\"c\":3}";
        const string right = "{\"a\":4,\"b\":5,\"c\":6}";
        var options = new DiffOptions { MaxChanges = 1 };

        Assert.False(JsonDiffer.DeepEquals(left, right, options));
    }

    [Fact]
    public void Diff_MaxNodeCountExceededByWideDocument_ThrowsLimitExceededException()
    {
        const string left = "{\"a\":{\"value\":1},\"b\":{\"value\":2},\"c\":{\"value\":3}}";
        var options = new DiffOptions { MaxNodeCount = 2 };

        var exception = Assert.Throws<JsonDiffLimitExceededException>(
            () => JsonDiffer.Diff(left, left, options));

        Assert.Contains("maximum node count limit of 2", exception.Message);
    }

    [Fact]
    public void Diff_MaxDepthAtBoundary_DoesNotThrow()
    {
        var options = new DiffOptions { MaxDepth = 2 };

        var changes = JsonDiffer.Diff(
            "{\"level1\":{\"level2\":1}}",
            "{\"level1\":{\"level2\":2}}",
            options);

        var change = Assert.Single(changes);
        Assert.Equal("/level1/level2", change.Path);
    }

    [Fact]
    public void Diff_DifferenceBeyondMaxDepth_IsReportedAtBoundary()
    {
        var options = new DiffOptions { MaxDepth = 2 };

        var changes = JsonDiffer.Diff(
            "{\"level1\":{\"level2\":{\"value\":1}}}",
            "{\"level1\":{\"level2\":{\"value\":2}}}",
            options);

        var change = Assert.Single(changes);
        Assert.Equal("/level1/level2", change.Path);
    }

    [Fact]
    public void Diff_MaxDepthZero_ThrowsArgumentOutOfRangeException()
    {
        var options = new DiffOptions { MaxDepth = 0 };

        Assert.Throws<ArgumentOutOfRangeException>(() => JsonDiffer.Diff("{}", "{}", options));
    }

    [Fact]
    public void Diff_NegativeMaxNodeCount_ThrowsArgumentOutOfRangeException()
    {
        var options = new DiffOptions { MaxNodeCount = -1 };

        Assert.Throws<ArgumentOutOfRangeException>(() => JsonDiffer.Diff("{}", "{}", options));
    }

    [Fact]
    public void Diff_MaxChangesZero_ThrowsArgumentOutOfRangeException()
    {
        var options = new DiffOptions { MaxChanges = 0 };

        Assert.Throws<ArgumentOutOfRangeException>(() => JsonDiffer.Diff("{}", "{}", options));
    }

    [Fact]
    public void DeepEquals_StringOverload_MaxNodeCountExceeded_ThrowsLimitExceededException()
    {
        const string json = "{\"outer\":{\"inner\":1}}";
        var options = new DiffOptions { MaxNodeCount = 1 };

        Assert.Throws<JsonDiffLimitExceededException>(() => JsonDiffer.DeepEquals(json, json, options));
    }

    [Fact]
    public void DeepEquals_JsonElementOverload_MaxNodeCountExceeded_ThrowsLimitExceededException()
    {
        using var document = JsonDocument.Parse("{\"outer\":{\"inner\":1}}");
        var options = new DiffOptions { MaxNodeCount = 1 };

        Assert.Throws<JsonDiffLimitExceededException>(
            () => JsonDiffer.DeepEquals(document.RootElement, document.RootElement, options));
    }

    [Fact]
    public void DeepEquals_DifferenceBeyondMaxDepth_ReturnsFalseWithoutThrowing()
    {
        var options = new DiffOptions { MaxDepth = 2 };

        var equal = JsonDiffer.DeepEquals(
            "{\"level1\":{\"level2\":{\"value\":1}}}",
            "{\"level1\":{\"level2\":{\"value\":2}}}",
            options);

        Assert.False(equal);
    }

    [Fact]
    public void DeepEquals_InvalidMaxChanges_ThrowsArgumentOutOfRangeException()
    {
        var options = new DiffOptions { MaxChanges = 0 };

        Assert.Throws<ArgumentOutOfRangeException>(() => JsonDiffer.DeepEquals("{}", "{}", options));
    }

    [Fact]
    public void Diff_MalformedJson_WrapsJsonException()
    {
        var exception = Assert.Throws<JsonDiffException>(() => JsonDiffer.Diff("{", "{}"));

        Assert.IsAssignableFrom<JsonException>(exception.InnerException);
    }

    private const int WideSize = 1_000;
    // System.Text.Json rejects nesting deeper than 64 levels, so this stays well below that.
    private const int NestedDepth = 50;

    /// <summary>
    /// Documents paired with their node count (root included), counted the way <see cref="JsonDiffer"/> counts them.
    /// </summary>
    public static TheoryData<string, int> LimitDocuments() => new()
    {
        { WideArray(WideSize), WideSize + 1 },
        { WideObject(WideSize), WideSize + 1 },
        { Nested(NestedDepth), NestedDepth + 1 },
    };

    [Theory]
    [MemberData(nameof(LimitDocuments))]
    public void Diff_DocumentOverMaxNodeCount_ThrowsLimitExceededException(string json, int nodeCount)
    {
        var options = new DiffOptions { MaxNodeCount = nodeCount - 1 };

        Assert.Throws<JsonDiffLimitExceededException>(() => JsonDiffer.Diff(json, json, options));
    }

    [Theory]
    [MemberData(nameof(LimitDocuments))]
    public void DeepEquals_DocumentOverMaxNodeCount_ThrowsLimitExceededException(string json, int nodeCount)
    {
        var options = new DiffOptions { MaxNodeCount = nodeCount - 1 };

        Assert.Throws<JsonDiffLimitExceededException>(() => JsonDiffer.DeepEquals(json, json, options));
    }

    [Theory]
    [MemberData(nameof(LimitDocuments))]
    public void Diff_DocumentAtMaxNodeCount_DoesNotThrow(string json, int nodeCount)
    {
        var options = new DiffOptions { MaxNodeCount = nodeCount };

        var changes = JsonDiffer.Diff(json, json, options);

        Assert.Empty(changes);
    }

    [Theory]
    [MemberData(nameof(LimitDocuments))]
    public void DeepEquals_DocumentAtMaxNodeCount_DoesNotThrow(string json, int nodeCount)
    {
        var options = new DiffOptions { MaxNodeCount = nodeCount };

        Assert.True(JsonDiffer.DeepEquals(json, json, options));
    }

    private static string WideArray(int count) =>
        "[" + string.Join(",", Enumerable.Repeat("0", count)) + "]";

    private static string WideObject(int count) =>
        "{" + string.Join(",", Enumerable.Range(0, count).Select(i => $"\"k{i}\":0")) + "}";

    private static string Nested(int depth) =>
        string.Concat(Enumerable.Repeat("{\"a\":", depth)) + "1" + new string('}', depth);
}
