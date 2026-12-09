using System.Text.Json;
using System.Threading;
using JsonDiff;
using Xunit;

namespace JsonDiff.Tests;

/// <summary>
/// Tests that <see cref="JsonDiffer.Diff(string, string, DiffOptions?, CancellationToken)"/> and its
/// <see cref="JsonElement"/> overload honor the supplied <see cref="CancellationToken"/>.
/// </summary>
public class CancellationTests
{
    /// <summary>
    /// A token that is already canceled must cause the diff to throw before any changes are produced.
    /// </summary>
    [Fact]
    public void PreCanceledToken_ThrowsOperationCanceledException()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            JsonDiffer.Diff("{\"a\":1}", "{\"a\":2}", cancellationToken: cts.Token));
    }

    /// <summary>
    /// A token canceled before a nested object/array comparison must abort the recursive walk.
    /// </summary>
    [Fact]
    public void PreCanceledToken_NestedDocument_ThrowsOperationCanceledException()
    {
        using var left = JsonDocument.Parse("{\"items\":[{\"x\":1},{\"x\":2}]}");
        using var right = JsonDocument.Parse("{\"items\":[{\"x\":3},{\"x\":2}]}");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            JsonDiffer.Diff(left.RootElement, right.RootElement, cancellationToken: cts.Token));
    }

    /// <summary>
    /// Omitting the token (default) must behave exactly like before: the diff completes normally.
    /// </summary>
    [Fact]
    public void DefaultToken_CompletesNormally()
    {
        var changes = JsonDiffer.Diff("{\"a\":1}", "{\"a\":2}");

        Assert.Single(changes);
    }

    /// <summary>
    /// A live, non-canceled token must not change the result.
    /// </summary>
    [Fact]
    public void LiveToken_ReturnsSameChanges()
    {
        using var cts = new CancellationTokenSource();

        var changes = JsonDiffer.Diff("{\"a\":1,\"b\":2}", "{\"a\":1,\"b\":3}", cancellationToken: cts.Token);

        Assert.Single(changes);
        Assert.Equal("/b", changes[0].Path);
    }
}
