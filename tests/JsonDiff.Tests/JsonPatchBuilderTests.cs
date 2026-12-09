using System.Text.Json.Nodes;
using JsonDiff;
using Xunit;

namespace JsonDiff.Tests;

/// <summary>
/// Tests for <see cref="JsonPatchBuilder"/>, checking the emitted RFC 6902 operations and that
/// they apply correctly through <see cref="PatchApplier"/>.
/// </summary>
public class JsonPatchBuilderTests
{
    /// <summary>
    /// Builds a patch covering every operation type, applies it with <see cref="PatchApplier"/>,
    /// and verifies the resulting document while leaving the original untouched.
    /// </summary>
    [Fact]
    public void AllOperations_BuiltPatch_AppliesWithPatchApplier()
    {
        // Arrange
        var source = JsonNode.Parse("""{"name":"a","tags":["x","y"],"meta":{"v":1,"old":true}}""")!;
        var originalText = source.ToJsonString();
        var expected = JsonNode.Parse("""{"name":"b","tags":["y","z"],"meta":{"v":1,"copy":1},"first":"x"}""");

        var builder = new JsonPatchBuilder()
            .Test("/name", JsonValue.Create("a"))
            .Replace("/name", JsonValue.Create("b"))
            .Add("/tags/-", JsonValue.Create("z"))
            .Remove("/meta/old")
            .Move("/tags/0", "/first")
            .Copy("/meta/v", "/meta/copy");

        // Act
        var patch = builder.Build();
        var result = PatchApplier.Apply(source, patch);

        // Assert
        Assert.True(JsonNode.DeepEquals(expected, result));
        Assert.Equal(originalText, source.ToJsonString());
    }

    /// <summary>
    /// Verifies that <see cref="JsonPatchBuilder.Build"/> emits operations in insertion order with
    /// the correct <c>op</c>, <c>path</c>, <c>from</c> and <c>value</c> members.
    /// </summary>
    [Fact]
    public void Build_EmitsRfc6902OperationShapes_InInsertionOrder()
    {
        // Arrange
        var builder = new JsonPatchBuilder()
            .Add("/a", JsonValue.Create(1))
            .Remove("/b")
            .Move("/c", "/d")
            .Copy("/e", "/f");

        // Act
        var patch = builder.Build();

        // Assert
        Assert.Equal(4, patch.Count);
        Assert.Equal("add", (string?)patch[0]!["op"]);
        Assert.Equal("/a", (string?)patch[0]!["path"]);
        Assert.Equal(1, (int?)patch[0]!["value"]);
        Assert.Equal("remove", (string?)patch[1]!["op"]);
        Assert.Null(patch[1]!["value"]);
        Assert.Equal("move", (string?)patch[2]!["op"]);
        Assert.Equal("/c", (string?)patch[2]!["from"]);
        Assert.Equal("/d", (string?)patch[2]!["path"]);
        Assert.Equal("copy", (string?)patch[3]!["op"]);
        Assert.Equal("/e", (string?)patch[3]!["from"]);
        Assert.Equal("/f", (string?)patch[3]!["path"]);
    }

    /// <summary>
    /// Verifies that a <c>test</c> operation whose expected value does not match makes
    /// <see cref="PatchApplier"/> throw instead of returning a partially patched document.
    /// </summary>
    [Fact]
    public void Test_WhenValueDiffers_PatchApplierThrows()
    {
        // Arrange
        var source = JsonNode.Parse("""{"name":"a"}""");
        var patch = new JsonPatchBuilder()
            .Test("/name", JsonValue.Create("not-a"))
            .Replace("/name", JsonValue.Create("b"))
            .Build();

        // Act
        var ex = Assert.Throws<JsonDiffException>(() => PatchApplier.Apply(source, patch));

        // Assert
        Assert.Equal("/name", ex.Path);
    }

    /// <summary>
    /// Verifies that a built patch is an independent tree, so mutating one build does not
    /// change the next build from the same builder.
    /// </summary>
    [Fact]
    public void Build_CalledTwice_ReturnsIndependentPatches()
    {
        // Arrange
        var builder = new JsonPatchBuilder().Add("/a", JsonValue.Create(1));
        var first = builder.Build();

        // Act
        first.Add(new JsonObject { ["op"] = "remove", ["path"] = "/zzz" });
        var second = builder.Build();

        // Assert
        Assert.Equal(2, first.Count);
        Assert.Equal(1, second.Count);
    }
}
