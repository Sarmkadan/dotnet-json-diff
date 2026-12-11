using System.Linq;
using JsonDiff;
using Xunit;

namespace JsonDiff.Tests;

/// <summary>
/// Tests how <see cref="ArrayComparison.KeyedBy"/> reads and compares keys: key value types, nested and escaped
/// selectors, non-object elements, and key selectors that resolve to an object. Paths are not asserted here.
/// </summary>
public class KeyedArrayKeyTests
{
    private static DiffOptions KeyedBy(string selector) => new()
    {
        ArrayComparison = ArrayComparison.KeyedBy,
        ArrayKeySelector = selector,
    };

    /// <summary>
    /// A numeric key is compared by its raw text, so 1 and 1.0 are different keys even with NumericTolerance on.
    /// </summary>
    [Fact]
    public void NumericKey_OneVsOnePointZero_TreatedAsDifferentKeys()
    {
        var changes = JsonDiffer.Diff(
            "[{\"id\":1,\"v\":\"x\"}]",
            "[{\"id\":1.0,\"v\":\"x\"}]",
            KeyedBy("/id"));

        Assert.Equal(new[] { ChangeKind.Removed, ChangeKind.Added }, changes.Select(c => c.Kind));
        Assert.Equal("1", changes[0].Left!.Value.GetProperty("id").GetRawText());
        Assert.Equal("1.0", changes[1].Right!.Value.GetProperty("id").GetRawText());
    }

    /// <summary>
    /// A string key "1" and a number key 1 collide on the same key, so the elements are paired and the key change
    /// is reported as Changed. Expected: they are different keys and are reported as Removed and Added.
    /// </summary>
    [Fact(Skip = "Known bug: KeyedBy keys the string \"1\" and the number 1 identically, so the elements pair up and the id is reported as Changed instead of Removed and Added.")]
    public void StringKey_OneAndNumberKeyOne_NotCollided()
    {
        var changes = JsonDiffer.Diff(
            "[{\"id\":\"1\",\"v\":\"x\"}]",
            "[{\"id\":1,\"v\":\"x\"}]",
            KeyedBy("/id"));

        Assert.Equal(new[] { ChangeKind.Removed, ChangeKind.Added }, changes.Select(c => c.Kind));
    }

    /// <summary>
    /// A selector with several segments reads the key from a nested property, so elements are matched by /meta/id
    /// regardless of order, and a change in a sibling property is reported as Changed with the new scalar values.
    /// </summary>
    [Fact]
    public void NestedSelector_MatchesByNestedKeyRegardlessOfOrder()
    {
        var changes = JsonDiffer.Diff(
            "[{\"meta\":{\"id\":\"a\"},\"v\":1},{\"meta\":{\"id\":\"b\"},\"v\":2}]",
            "[{\"meta\":{\"id\":\"b\"},\"v\":2},{\"meta\":{\"id\":\"a\"},\"v\":5}]",
            KeyedBy("/meta/id"));

        var c = Assert.Single(changes);
        Assert.Equal(ChangeKind.Changed, c.Kind);
        Assert.Equal(1, c.Left!.Value.GetInt32());
        Assert.Equal(5, c.Right!.Value.GetInt32());
    }

    /// <summary>
    /// An escaped segment ~1 in the selector decodes to "/", so "/a~1b" reads the property named "a/b".
    /// </summary>
    [Fact]
    public void EscapedSelector_ReadsPropertyWithSlashInName()
    {
        var changes = JsonDiffer.Diff(
            "[{\"a/b\":7,\"v\":1}]",
            "[{\"a/b\":7,\"v\":2}]",
            KeyedBy("/a~1b"));

        var c = Assert.Single(changes);
        Assert.Equal(ChangeKind.Changed, c.Kind);
        Assert.Equal(1, c.Left!.Value.GetInt32());
        Assert.Equal(2, c.Right!.Value.GetInt32());
    }

    /// <summary>
    /// The unescaped selector "/a/b" reads a nested property a then b, which does not exist, so the elements are
    /// unkeyed and reported as Removed and Added.
    /// </summary>
    [Fact]
    public void UnescapedSelector_ForSlashInName_ElementsUnkeyed()
    {
        var changes = JsonDiffer.Diff(
            "[{\"a/b\":7,\"v\":1}]",
            "[{\"a/b\":7,\"v\":2}]",
            KeyedBy("/a/b"));

        Assert.Equal(new[] { ChangeKind.Removed, ChangeKind.Added }, changes.Select(c => c.Kind));
    }

    /// <summary>
    /// Elements that are not objects have no key, so identical scalar arrays are reported as every element removed
    /// and re-added: Removed in descending index order, then Added in ascending order.
    /// </summary>
    [Fact]
    public void NonObjectElements_AreUnkeyed_ReportedAsRemovedAndAdded()
    {
        var changes = JsonDiffer.Diff(
            "[1,2]",
            "[1,2]",
            KeyedBy("/id"));

        Assert.Equal(
            new[] { (ChangeKind.Removed, "2"), (ChangeKind.Removed, "1"), (ChangeKind.Added, "1"), (ChangeKind.Added, "2") },
            changes.Select(c => (c.Kind, (c.Left ?? c.Right)!.Value.GetRawText())));
    }

    /// <summary>
    /// A selector that resolves to an object is not a string or number, so the element is unkeyed and the pair is
    /// reported as Removed and Added rather than diffed.
    /// </summary>
    [Fact]
    public void KeyResolvesToObject_ElementUnkeyed_RemovedAndAdded()
    {
        var changes = JsonDiffer.Diff(
            "[{\"id\":{\"x\":1},\"v\":1}]",
            "[{\"id\":{\"x\":1},\"v\":2}]",
            KeyedBy("/id"));

        Assert.Equal(new[] { ChangeKind.Removed, ChangeKind.Added }, changes.Select(c => c.Kind));
        Assert.Equal(1, changes[0].Left!.Value.GetProperty("v").GetInt32());
        Assert.Equal(2, changes[1].Right!.Value.GetProperty("v").GetInt32());
    }
}
