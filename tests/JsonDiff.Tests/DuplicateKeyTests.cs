using System.Linq;
using JsonDiff;
using Xunit;

namespace JsonDiff.Tests;

/// <summary>
/// Tests the last-wins policy for duplicate object keys.
/// JSON permits repeated keys within an object; the differ resolves them to the
/// value of the last occurrence, matching System.Text.Json's dictionary deserialization.
/// </summary>
public class DuplicateKeyTests
{
    /// <summary>
    /// Duplicate key on the left side: only the last occurrence participates.
    /// </summary>
    [Fact]
    public void DuplicateKeyOnLeft_LastValueWins()
    {
        var changes = JsonDiffer.Diff("{\"a\":1,\"a\":2}", "{\"a\":2}");
        Assert.Empty(changes);
    }

    /// <summary>
    /// Duplicate key on the right side: only the last occurrence participates.
    /// </summary>
    [Fact]
    public void DuplicateKeyOnRight_LastValueWins()
    {
        var changes = JsonDiffer.Diff("{\"a\":2}", "{\"a\":1,\"a\":2}");
        Assert.Empty(changes);
    }

    /// <summary>
    /// Duplicate keys on both sides: last occurrences are compared against each other.
    /// </summary>
    [Fact]
    public void DuplicateKeysOnBothSides_LastValuesAreCompared()
    {
        var changes = JsonDiffer.Diff("{\"a\":1,\"a\":2}", "{\"a\":9,\"a\":2}");
        Assert.Empty(changes);
    }

    /// <summary>
    /// When the last occurrences differ, exactly one change is reported for the key.
    /// </summary>
    [Fact]
    public void DuplicateKey_DifferingLastValues_ReportSingleChange()
    {
        var changes = JsonDiffer.Diff("{\"a\":1,\"a\":2}", "{\"a\":2,\"a\":3}");
        var c = Assert.Single(changes);
        Assert.Equal(ChangeKind.Changed, c.Kind);
        Assert.Equal("/a", c.Path);
        Assert.Equal(2, c.Left!.Value.GetInt32());
        Assert.Equal(3, c.Right!.Value.GetInt32());
    }

    /// <summary>
    /// A duplicated key missing from the other side is reported once, not per occurrence.
    /// </summary>
    [Fact]
    public void DuplicateKey_RemovedProperty_ReportedOnce()
    {
        var changes = JsonDiffer.Diff("{\"a\":1,\"a\":2}", "{}");
        var c = Assert.Single(changes);
        Assert.Equal(ChangeKind.Removed, c.Kind);
        Assert.Equal("/a", c.Path);
        Assert.Equal(2, c.Left!.Value.GetInt32());
    }

    /// <summary>
    /// DeepEquals applies the same last-wins policy as Diff.
    /// </summary>
    [Fact]
    public void DeepEquals_DuplicateKeys_LastValueWins()
    {
        Assert.True(JsonDiffer.DeepEquals("{\"a\":1,\"a\":2}", "{\"a\":2}"));
        Assert.False(JsonDiffer.DeepEquals("{\"a\":2,\"a\":1}", "{\"a\":2}"));
    }

    /// <summary>
    /// Duplicate keys inside nested objects are also resolved last-wins.
    /// </summary>
    [Fact]
    public void DuplicateKeys_InNestedObject_LastValueWins()
    {
        var changes = JsonDiffer.Diff("{\"o\":{\"x\":1,\"x\":2}}", "{\"o\":{\"x\":2}}");
        Assert.Empty(changes);
    }

    private static DiffOptions IgnoreCase() => new() { IgnorePropertyCase = true };

    /// <summary>
    /// With IgnorePropertyCase, case-colliding keys on the left fold into one property; the last occurrence's value is used.
    /// </summary>
    [Fact]
    public void IgnoreCase_CollidingKeysOnLeftOnly_LastValueWins()
    {
        var changes = JsonDiffer.Diff("{\"a\":1,\"A\":2}", "{\"a\":2}", IgnoreCase());
        Assert.Empty(changes);
    }

    /// <summary>
    /// Colliding keys on the left only: the folded property is compared using its last value (2), not the first (1).
    /// </summary>
    [Fact]
    public void IgnoreCase_CollidingKeysOnLeftOnly_DifferingValue_ReportsLastLeftValue()
    {
        var changes = JsonDiffer.Diff("{\"a\":1,\"A\":2}", "{\"a\":1}", IgnoreCase());
        var c = Assert.Single(changes);
        Assert.Equal(ChangeKind.Changed, c.Kind);
        Assert.Equal("/a", c.Path);
        Assert.Equal(2, c.Left!.Value.GetInt32());
        Assert.Equal(1, c.Right!.Value.GetInt32());
    }

    /// <summary>
    /// Case-colliding keys on the right only: the folded property is compared using its last value.
    /// </summary>
    [Fact]
    public void IgnoreCase_CollidingKeysOnRightOnly_LastValueWins()
    {
        var changes = JsonDiffer.Diff("{\"a\":2}", "{\"a\":1,\"A\":2}", IgnoreCase());
        Assert.Empty(changes);
    }

    /// <summary>
    /// Colliding keys on the right only, with a different last value: reported as Changed at the left spelling.
    /// </summary>
    [Fact]
    public void IgnoreCase_CollidingKeysOnRightOnly_DifferingValue_ReportsLastRightValue()
    {
        var changes = JsonDiffer.Diff("{\"a\":2}", "{\"a\":1,\"A\":3}", IgnoreCase());
        var c = Assert.Single(changes);
        Assert.Equal(ChangeKind.Changed, c.Kind);
        Assert.Equal("/a", c.Path);
        Assert.Equal(2, c.Left!.Value.GetInt32());
        Assert.Equal(3, c.Right!.Value.GetInt32());
    }

    /// <summary>
    /// Colliding keys missing from the right are reported once as Removed, with the last left value.
    /// </summary>
    [Fact]
    public void IgnoreCase_CollidingKeysRemoved_ReportedOnceWithLastValue()
    {
        var changes = JsonDiffer.Diff("{\"a\":1,\"A\":2}", "{}", IgnoreCase());
        var c = Assert.Single(changes);
        Assert.Equal(ChangeKind.Removed, c.Kind);
        Assert.Equal("/a", c.Path);
        Assert.Equal(2, c.Left!.Value.GetInt32());
    }

    /// <summary>
    /// Colliding keys added on the right are reported once as Added, using the first-seen right spelling and the last value.
    /// </summary>
    [Fact]
    public void IgnoreCase_CollidingKeysAdded_UsesFirstSeenSpellingAndLastValue()
    {
        var changes = JsonDiffer.Diff("{}", "{\"A\":1,\"a\":2}", IgnoreCase());
        var c = Assert.Single(changes);
        Assert.Equal(ChangeKind.Added, c.Kind);
        Assert.Equal("/A", c.Path);
        Assert.Equal(2, c.Right!.Value.GetInt32());
    }

    /// <summary>
    /// Colliding keys with different spellings on both sides that end with equal last values produce no change.
    /// </summary>
    [Fact]
    public void IgnoreCase_CollidingKeysOnBothSides_DifferentSpellings_EqualLastValues_NoChange()
    {
        var changes = JsonDiffer.Diff("{\"a\":1,\"A\":2}", "{\"A\":1,\"a\":2}", IgnoreCase());
        Assert.Empty(changes);
    }

    /// <summary>
    /// Colliding keys on both sides with different spellings and last values: Changed is reported at the
    /// left-side first-seen spelling ("a"), with the last value from each side.
    /// </summary>
    [Fact]
    public void IgnoreCase_CollidingKeysOnBothSides_DifferentSpellings_ReportsLeftSpelling()
    {
        var changes = JsonDiffer.Diff("{\"a\":1,\"A\":2}", "{\"A\":1,\"a\":3}", IgnoreCase());
        var c = Assert.Single(changes);
        Assert.Equal(ChangeKind.Changed, c.Kind);
        Assert.Equal("/a", c.Path);
        Assert.Equal(2, c.Left!.Value.GetInt32());
        Assert.Equal(3, c.Right!.Value.GetInt32());
    }

    /// <summary>
    /// A Changed property under IgnorePropertyCase reports the left document's spelling in its Path ("Items" vs "items" gives /Items).
    /// </summary>
    [Fact]
    public void IgnoreCase_ChangedProperty_PathUsesLeftSpelling()
    {
        var changes = JsonDiffer.Diff("{\"Items\":1}", "{\"items\":2}", IgnoreCase());
        var c = Assert.Single(changes);
        Assert.Equal(ChangeKind.Changed, c.Kind);
        Assert.Equal("/Items", c.Path);
    }

    /// <summary>
    /// Nested Changed property under IgnorePropertyCase: the Path keeps the left spelling at every level.
    /// </summary>
    [Fact]
    public void IgnoreCase_NestedChangedProperty_PathUsesLeftSpellingAtEachLevel()
    {
        var changes = JsonDiffer.Diff("{\"Items\":{\"Qty\":1}}", "{\"items\":{\"qty\":2}}", IgnoreCase());
        var c = Assert.Single(changes);
        Assert.Equal("/Items/Qty", c.Path);
    }

    /// <summary>
    /// DeepEquals agrees with Diff (no changes) for case-colliding inputs under IgnorePropertyCase.
    /// </summary>
    [Theory]
    [InlineData("{\"a\":1,\"A\":2}", "{\"a\":2}", true)]
    [InlineData("{\"a\":1,\"A\":2}", "{\"a\":1}", false)]
    [InlineData("{\"a\":2}", "{\"a\":1,\"A\":2}", true)]
    [InlineData("{\"a\":1,\"A\":2}", "{\"A\":1,\"a\":2}", true)]
    [InlineData("{\"a\":1,\"A\":2}", "{\"A\":1,\"a\":3}", false)]
    [InlineData("{\"Items\":1}", "{\"items\":2}", false)]
    [InlineData("{\"a\":1,\"A\":2}", "{}", false)]
    [InlineData("{}", "{\"A\":1,\"a\":2}", false)]
    public void IgnoreCase_CollidingKeys_DeepEqualsAgreesWithDiff(string left, string right, bool expectedEqual)
    {
        var options = IgnoreCase();

        var changes = JsonDiffer.Diff(left, right, options);
        var deepEqual = JsonDiffer.DeepEquals(left, right, options);

        Assert.Equal(expectedEqual, changes.Count == 0);
        Assert.Equal(changes.Count == 0, deepEqual);
    }
}
