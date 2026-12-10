using System.Text.Json.Nodes;
using JsonDiff;
using Xunit;

namespace JsonDiff.Tests;

/// <summary>
/// Round-trip tests: diff two documents, render the changes with <see cref="JsonPatchFormatter"/>,
/// apply the resulting patch with <see cref="PatchApplier"/>, and check the result equals the target.
/// These catch removal ordering that is valid per change but invalid when applied sequentially.
/// </summary>
public class JsonPatchApplyRoundTripTests
{
    private static DiffOptions ShiftOptions => new() { DetectArrayShifts = true };

    /// <summary>
    /// Diffs <paramref name="left"/> against <paramref name="right"/>, applies the generated JSON Patch
    /// to <paramref name="left"/>, and returns the patched document.
    /// </summary>
    private static JsonNode? DiffPatchApply(string left, string right, DiffOptions? options)
    {
        var changes = JsonDiffer.Diff(left, right, options);
        var patch = JsonNode.Parse(JsonPatchFormatter.ToJsonPatch(changes))!;
        return PatchApplier.Apply(JsonNode.Parse(left), patch);
    }

    /// <summary>
    /// Removing two trailing elements must emit removals from the highest index down, so the patch
    /// applies without an out-of-range index.
    /// </summary>
    [Fact]
    public void TrailingRemovalOfTwoElements_PatchApplies_ResultMatchesTarget()
    {
        // Arrange
        const string left = "[1,2,3,4]";
        const string right = "[1,2]";
        var expected = JsonNode.Parse(right);

        // Act
        var result = DiffPatchApply(left, right, options: null);

        // Assert
        Assert.True(JsonNode.DeepEquals(expected, result));
    }

    /// <summary>
    /// Removing leading elements with array shift detection must emit removals from the highest index
    /// down, so each remove still targets the element that was meant to go.
    /// </summary>
    [Fact]
    public void LeadingRemoval_WithShiftDetection_PatchApplies_ResultMatchesTarget()
    {
        // Arrange
        const string left = "[1,2,3,4]";
        const string right = "[3,4]";
        var expected = JsonNode.Parse(right);

        // Act
        var result = DiffPatchApply(left, right, ShiftOptions);

        // Assert
        Assert.True(JsonNode.DeepEquals(expected, result));
    }

    /// <summary>
    /// Removing a contiguous run from the middle with array shift detection must emit removals from the
    /// highest index down, so the patch yields the target array rather than a shifted one.
    /// </summary>
    [Fact]
    public void MidArrayRemovedRun_WithShiftDetection_PatchApplies_ResultMatchesTarget()
    {
        // Arrange
        const string left = "[1,2,3,4,5]";
        const string right = "[1,4,5]";
        var expected = JsonNode.Parse(right);

        // Act
        var result = DiffPatchApply(left, right, ShiftOptions);

        // Assert
        Assert.True(JsonNode.DeepEquals(expected, result));
    }
}
