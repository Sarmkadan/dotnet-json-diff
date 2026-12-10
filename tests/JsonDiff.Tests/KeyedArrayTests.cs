using System.Linq;
using JsonDiff;
using Xunit;

namespace JsonDiff.Tests;

/// <summary>
/// Tests <see cref="ArrayComparison.KeyedBy"/> path reporting: unkeyed elements, added elements,
/// matched/removed index resolution, and duplicate keys within one array.
/// </summary>
public class KeyedArrayTests
{
    private static readonly DiffOptions KeyedById = new()
    {
        ArrayComparison = ArrayComparison.KeyedBy,
        ArrayKeySelector = "/id",
    };

    /// <summary>
    /// An element whose key cannot be read is reported at its own index, not at the array path.
    /// </summary>
    [Fact]
    public void UnkeyedLeftElement_ReportedAtItsOwnIndex()
    {
        var changes = JsonDiffer.Diff(
            "[{\"id\":1},{\"name\":\"nokey\"},{\"id\":2}]",
            "[{\"id\":1},{\"id\":2}]",
            KeyedById);

        var c = Assert.Single(changes);
        Assert.Equal(ChangeKind.Removed, c.Kind);
        Assert.Equal("/1", c.Path);
        Assert.Equal("nokey", c.Left!.Value.GetProperty("name").GetString());
    }

    /// <summary>
    /// An unkeyed element on the right is reported as Added at its own index in the right array.
    /// </summary>
    [Fact]
    public void UnkeyedRightElement_ReportedAtItsOwnIndex()
    {
        var changes = JsonDiffer.Diff(
            "[{\"id\":1}]",
            "[{\"name\":\"nokey\"},{\"id\":1}]",
            KeyedById);

        var c = Assert.Single(changes);
        Assert.Equal(ChangeKind.Added, c.Kind);
        Assert.Equal("/0", c.Path);
        Assert.Equal("nokey", c.Right!.Value.GetProperty("name").GetString());
    }

    /// <summary>
    /// An added element is reported at its index in the right array, not at left length plus index.
    /// </summary>
    [Fact]
    public void AddedElement_ReportedAtItsIndexInRightArray()
    {
        var changes = JsonDiffer.Diff(
            "[{\"id\":1},{\"id\":2}]",
            "[{\"id\":0},{\"id\":1},{\"id\":2}]",
            KeyedById);

        var c = Assert.Single(changes);
        Assert.Equal(ChangeKind.Added, c.Kind);
        Assert.Equal("/0", c.Path);
        Assert.Equal(0, c.Right!.Value.GetProperty("id").GetInt32());
    }

    /// <summary>
    /// Matched elements use their left index for nested changes; removed elements use their left index.
    /// Removals come out in descending index order.
    /// </summary>
    [Fact]
    public void MatchedAndRemovedElements_UseLeftIndices_RemovedDescending()
    {
        var changes = JsonDiffer.Diff(
            "[{\"id\":\"a\",\"v\":1},{\"id\":\"b\",\"v\":2},{\"id\":\"c\"}]",
            "[{\"id\":\"b\",\"v\":3}]",
            KeyedById);

        Assert.Equal(
            new[] { (ChangeKind.Changed, "/1/v"), (ChangeKind.Removed, "/2"), (ChangeKind.Removed, "/0") },
            changes.Select(c => (c.Kind, c.Path)));
    }

    /// <summary>
    /// A duplicate key on the left: the first occurrence is matched, the later one is Removed at its own index.
    /// </summary>
    [Fact]
    public void DuplicateKeyOnLeft_LaterOccurrenceRemovedAtOwnIndex()
    {
        var changes = JsonDiffer.Diff(
            "[{\"id\":1,\"v\":\"first\"},{\"id\":1,\"v\":\"second\"}]",
            "[{\"id\":1,\"v\":\"first\"}]",
            KeyedById);

        var c = Assert.Single(changes);
        Assert.Equal(ChangeKind.Removed, c.Kind);
        Assert.Equal("/1", c.Path);
        Assert.Equal("second", c.Left!.Value.GetProperty("v").GetString());
    }

    /// <summary>
    /// A duplicate key on the right: the first occurrence is matched, the later one is Added at its own index.
    /// </summary>
    [Fact]
    public void DuplicateKeyOnRight_LaterOccurrenceAddedAtOwnIndex()
    {
        var changes = JsonDiffer.Diff(
            "[{\"id\":1}]",
            "[{\"id\":1},{\"id\":1,\"x\":true}]",
            KeyedById);

        var c = Assert.Single(changes);
        Assert.Equal(ChangeKind.Added, c.Kind);
        Assert.Equal("/1", c.Path);
    }

    /// <summary>
    /// Duplicates on both sides: first occurrences are compared, the extra left and right duplicates are
    /// reported as Removed and Added at their own indices, and nothing is silently dropped.
    /// </summary>
    [Fact]
    public void DuplicatesOnBothSides_FirstPairedExtrasReportedAtOwnIndices()
    {
        var changes = JsonDiffer.Diff(
            "[{\"id\":1,\"v\":1},{\"id\":1,\"v\":2}]",
            "[{\"id\":1,\"v\":9},{\"id\":1,\"v\":2}]",
            KeyedById);

        Assert.Equal(
            new[] { (ChangeKind.Changed, "/0/v"), (ChangeKind.Removed, "/1"), (ChangeKind.Added, "/1") },
            changes.Select(c => (c.Kind, c.Path)));
    }
}
