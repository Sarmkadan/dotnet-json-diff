using System;
using System.Text.Json;
using Xunit;

namespace JsonDiff.Tests;

/// <summary>
/// Tests for <see cref="JsonMergePatchFormatter"/> covering the cases RFC 7386 cannot express:
/// explicit JSON null values and object-to-object replacement.
/// </summary>
public class JsonMergePatchFormatterTests
{
    [Fact]
    public void ChangedToNull_Throws()
    {
        // Arrange
        var changes = JsonDiffer.Diff("""{"a":1}""", """{"a":null}""");

        // Act
        var ex = Assert.Throws<NotSupportedException>(() => JsonMergePatchFormatter.ToJsonMergePatch(changes));

        // Assert
        Assert.Contains("/a", ex.Message);
    }

    [Fact]
    public void AddedAsNull_Throws()
    {
        // Arrange
        var changes = JsonDiffer.Diff("""{}""", """{"a":null}""");

        // Act & Assert
        Assert.Throws<NotSupportedException>(() => JsonMergePatchFormatter.ToJsonMergePatch(changes));
    }

    [Fact]
    public void ChangedObjectToObject_Throws()
    {
        // Arrange: MaxDepth = 1 makes the differ report /a as one Changed entry holding both objects.
        var changes = JsonDiffer.Diff(
            """{"a":{"x":1,"stale":2}}""",
            """{"a":{"x":3}}""",
            new DiffOptions { MaxDepth = 1 });

        // Act & Assert: a merge would keep "stale", so the formatter must refuse.
        var ex = Assert.Throws<NotSupportedException>(() => JsonMergePatchFormatter.ToJsonMergePatch(changes));
        Assert.Contains("/a", ex.Message);
    }

    [Fact]
    public void RemovedProperty_StillFormatsAsNull()
    {
        // Arrange
        var changes = JsonDiffer.Diff("""{"a":1,"b":2}""", """{"a":1}""");

        // Act
        var patch = JsonMergePatchFormatter.ToJsonMergePatch(changes);

        // Assert
        Assert.Equal("""{"b":null}""", patch);
    }

    [Fact]
    public void ScalarChangedToObject_FormatsValue()
    {
        // Arrange: the target value is not an object, so a merge assigns the new object as a whole.
        var changes = JsonDiffer.Diff("""{"a":1}""", """{"a":{"x":1}}""");

        // Act
        var patch = JsonMergePatchFormatter.ToJsonMergePatch(changes);

        // Assert
        Assert.Equal("""{"a":{"x":1}}""", patch);
    }
}
