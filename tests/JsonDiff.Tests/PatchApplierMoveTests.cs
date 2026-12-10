using System.Text.Json.Nodes;
using JsonDiff;
using Xunit;

namespace JsonDiff.Tests;

/// <summary>
/// Tests for the <c>move</c> operation in <see cref="PatchApplier"/>, covering RFC 6902 section 4.4 edge cases.
/// </summary>
public class PatchApplierMoveTests
{
    /// <summary>
    /// Moving a location onto its own path leaves the document unchanged.
    /// </summary>
    [Fact]
    public void MoveToSamePath_ObjectMember_ReturnsUnchangedDocument()
    {
        // Arrange
        var source = JsonNode.Parse("""{"a":1,"b":{"c":2}}""")!;
        var patch = JsonNode.Parse("""[{"op":"move","from":"/b/c","path":"/b/c"}]""")!;

        // Act
        var result = PatchApplier.Apply(source, patch);

        // Assert
        Assert.True(JsonNode.DeepEquals(source, result));
    }

    /// <summary>
    /// Moving an array element onto its own index leaves the array order unchanged.
    /// </summary>
    [Fact]
    public void MoveToSamePath_ArrayElement_KeepsOrder()
    {
        // Arrange
        var source = JsonNode.Parse("""{"arr":[1,2,3]}""")!;
        var patch = JsonNode.Parse("""[{"op":"move","from":"/arr/1","path":"/arr/1"}]""")!;

        // Act
        var result = PatchApplier.Apply(source, patch);

        // Assert
        Assert.Equal("""{"arr":[1,2,3]}""", result!.ToJsonString());
    }

    /// <summary>
    /// Moving to the same path still requires the source to exist.
    /// </summary>
    [Fact]
    public void MoveToSamePath_MissingSource_Throws()
    {
        // Arrange
        var source = JsonNode.Parse("""{"a":1}""")!;
        var patch = JsonNode.Parse("""[{"op":"move","from":"/missing","path":"/missing"}]""")!;

        // Act & Assert
        Assert.Throws<JsonDiffException>(() => PatchApplier.Apply(source, patch));
    }

    /// <summary>
    /// Moving a location into one of its own descendants is rejected.
    /// </summary>
    [Theory]
    [InlineData("/a", "/a/b")]
    [InlineData("/a", "/a/b/c")]
    public void MoveIntoOwnChild_Throws(string from, string path)
    {
        // Arrange
        var source = JsonNode.Parse("""{"a":{"b":{}}}""")!;
        var patch = new JsonArray(new JsonObject { ["op"] = "move", ["from"] = from, ["path"] = path });

        // Act & Assert
        Assert.Throws<JsonDiffException>(() => PatchApplier.Apply(source, patch));
    }

    /// <summary>
    /// Moving the document root is rejected, whether the destination is a child or the root itself.
    /// </summary>
    [Theory]
    [InlineData("/a")]
    [InlineData("")]
    public void MoveFromRoot_Throws(string path)
    {
        // Arrange
        var source = JsonNode.Parse("""{"a":1}""")!;
        var patch = new JsonArray(new JsonObject { ["op"] = "move", ["from"] = "", ["path"] = path });

        // Act & Assert
        Assert.Throws<JsonDiffException>(() => PatchApplier.Apply(source, patch));
    }

    /// <summary>
    /// Moving a value between two object members removes it from the source and adds it to the destination.
    /// </summary>
    [Fact]
    public void MoveBetweenObjectMembers_MovesValue()
    {
        // Arrange
        var source = JsonNode.Parse("""{"a":1,"b":{"c":2}}""")!;
        var patch = JsonNode.Parse("""[{"op":"move","from":"/a","path":"/b/d"}]""")!;
        var expected = JsonNode.Parse("""{"b":{"c":2,"d":1}}""");

        // Act
        var result = PatchApplier.Apply(source, patch);

        // Assert
        Assert.True(JsonNode.DeepEquals(expected, result));
    }

    /// <summary>
    /// Moving an array element to a later index removes it first, then inserts it at the destination index.
    /// </summary>
    [Fact]
    public void MoveBetweenArrayIndices_MovesValue()
    {
        // Arrange
        var source = JsonNode.Parse("""{"arr":[1,2,3]}""")!;
        var patch = JsonNode.Parse("""[{"op":"move","from":"/arr/0","path":"/arr/2"}]""")!;
        var expected = JsonNode.Parse("""{"arr":[2,3,1]}""");

        // Act
        var result = PatchApplier.Apply(source, patch);

        // Assert
        Assert.True(JsonNode.DeepEquals(expected, result));
    }
}
