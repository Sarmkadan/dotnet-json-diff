using System.Linq;
using System.Threading;
using JsonDiff;
using Xunit;

namespace JsonDiff.Tests;

/// <summary>
/// Tests the <see cref="ArrayComparison.Unordered"/> path: change paths, node limits and cancellation.
/// </summary>
public class UnorderedArrayTests
{
    /// <summary>
    /// An element present only on the right must be reported at its index in the right array.
    /// </summary>
    [Fact]
    public void ExtraElementOnRight_AddedPathUsesRightIndex()
    {
        // Arrange
        const string left = "{\"tags\":[\"a\",\"b\"]}";
        const string right = "{\"tags\":[\"x\",\"a\",\"b\"]}";
        var options = new DiffOptions { ArrayComparison = ArrayComparison.Unordered };

        // Act
        var changes = JsonDiffer.Diff(left, right, options);

        // Assert
        var change = Assert.Single(changes);
        Assert.Equal(ChangeKind.Added, change.Kind);
        Assert.Equal("/tags/0", change.Path);
        Assert.Equal("x", change.Right!.Value.GetString());
    }

    /// <summary>
    /// A large unordered array whose matched elements exceed a small MaxNodeCount must throw the limit exception.
    /// </summary>
    [Fact]
    public void LargeUnorderedArray_SmallMaxNodeCount_ThrowsLimitExceededException()
    {
        // Arrange
        var values = Enumerable.Range(0, 50).Select(i => i.ToString());
        var json = "{\"items\":[" + string.Join(",", values) + "]}";
        var options = new DiffOptions { ArrayComparison = ArrayComparison.Unordered, MaxNodeCount = 10 };

        // Act & Assert
        Assert.Throws<JsonDiffLimitExceededException>(() => JsonDiffer.Diff(json, json, options));
    }

    /// <summary>
    /// A token that is already canceled must abort an unordered array comparison.
    /// </summary>
    [Fact]
    public void PreCanceledToken_UnorderedArray_ThrowsOperationCanceledException()
    {
        // Arrange
        const string left = "{\"tags\":[\"a\",\"b\"]}";
        const string right = "{\"tags\":[\"b\",\"a\"]}";
        var options = new DiffOptions { ArrayComparison = ArrayComparison.Unordered };
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert
        Assert.Throws<OperationCanceledException>(() =>
            JsonDiffer.Diff(left, right, options, cts.Token));
    }
}
