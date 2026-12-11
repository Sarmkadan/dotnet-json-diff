using JsonDiff;
using Xunit;

namespace JsonDiff.Tests;

/// <summary>
/// Tests the fluent <see cref="DiffOptionsBuilder"/> returned by <see cref="DiffOptions.CreateBuilder"/>.
/// </summary>
public class DiffOptionsBuilderTests
{
    [Fact]
    public void NoCalls_Build_ReturnsDefaultValues()
    {
        // Arrange
        var builder = DiffOptions.CreateBuilder();

        // Act
        var options = builder.Build();

        // Assert
        var defaults = new DiffOptions();
        Assert.Equal(defaults.ArrayComparison, options.ArrayComparison);
        Assert.Equal(defaults.IgnorePropertyCase, options.IgnorePropertyCase);
        Assert.Equal(defaults.MaxDepth, options.MaxDepth);
        Assert.Equal(defaults.NumericTolerance, options.NumericTolerance);
    }

    [Fact]
    public void IgnoreArrayOrder_Build_SetsUnorderedComparison()
    {
        // Arrange
        var builder = DiffOptions.CreateBuilder().IgnoreArrayOrder();

        // Act
        var options = builder.Build();

        // Assert
        Assert.Equal(ArrayComparison.Unordered, options.ArrayComparison);
    }

    [Fact]
    public void IgnoreCase_Build_SetsIgnorePropertyCase()
    {
        // Arrange
        var builder = DiffOptions.CreateBuilder().IgnoreCase();

        // Act
        var options = builder.Build();

        // Assert
        Assert.True(options.IgnorePropertyCase);
    }

    [Fact]
    public void MaxDepth_Build_SetsMaxDepth()
    {
        // Arrange
        var builder = DiffOptions.CreateBuilder().MaxDepth(3);

        // Act
        var options = builder.Build();

        // Assert
        Assert.Equal(3, options.MaxDepth);
    }

    [Fact]
    public void MaxDepth_NonPositive_Build_Throws()
    {
        // Arrange
        var builder = DiffOptions.CreateBuilder().MaxDepth(0);

        // Act
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => builder.Build());

        // Assert
        Assert.Equal("MaxDepth", ex.ParamName);
    }

    [Fact]
    public void ChainedCalls_Build_CombinesAllOptions()
    {
        // Arrange
        var builder = DiffOptions.CreateBuilder()
            .IgnoreArrayOrder()
            .IgnoreCase()
            .MaxDepth(5);

        // Act
        var options = builder.Build();

        // Assert
        Assert.Equal(ArrayComparison.Unordered, options.ArrayComparison);
        Assert.True(options.IgnorePropertyCase);
        Assert.Equal(5, options.MaxDepth);
    }

    [Fact]
    public void Build_CalledTwice_ReturnsIndependentInstances()
    {
        // Arrange
        var builder = DiffOptions.CreateBuilder().IgnoreCase();
        var first = builder.Build();

        // Act
        builder.MaxDepth(2);
        var second = builder.Build();

        // Assert
        Assert.NotSame(first, second);
        Assert.Null(first.MaxDepth);
        Assert.Equal(2, second.MaxDepth);
    }

    [Fact]
    public void IgnoreCase_BuiltOptions_TreatsDifferentlyCasedKeysAsEqual()
    {
        // Arrange
        const string left = "{\"Name\":1}";
        const string right = "{\"name\":1}";
        var options = DiffOptions.CreateBuilder().IgnoreCase().Build();

        // Act
        var changes = JsonDiffer.Diff(left, right, options);

        // Assert
        Assert.Empty(changes);
    }
}
