using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using JsonDiff;
using Xunit;

namespace JsonDiff.Tests;

/// <summary>
/// Tests input validation for JsonDifferExtensions string-based entry points.
/// Ensures proper exception types are thrown for invalid inputs and that
/// duplicate key behavior is properly documented.
/// </summary>
public class InputValidationTests
{
    #region Diff(string, string) validation

    [Fact]
    public void Diff_StringString_NullLeft_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => ((string)null!).Diff("{\"a\":1}"));
        Assert.Equal("left", ex.ParamName);
    }

    [Fact]
    public void Diff_StringString_NullRight_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => "{\"a\":1}".Diff(null!));
        Assert.Equal("right", ex.ParamName);
    }

    [Fact]
    public void Diff_StringString_EmptyLeft_ThrowsArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() => string.Empty.Diff("{\"a\":1}"));
        Assert.Equal("left", ex.ParamName);
    }

    [Fact]
    public void Diff_StringString_WhitespaceLeft_ThrowsArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() => "   \n\t  ".Diff("{\"a\":1}"));
        Assert.Equal("left", ex.ParamName);
    }

    [Fact]
    public void Diff_StringString_EmptyRight_ThrowsArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() => "{\"a\":1}".Diff(string.Empty));
        Assert.Equal("right", ex.ParamName);
    }

    [Fact]
    public void Diff_StringString_WhitespaceRight_ThrowsArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() => "{\"a\":1}".Diff("   \n\t  "));
        Assert.Equal("right", ex.ParamName);
    }

    [Fact]
    public void Diff_StringString_InvalidJsonLeft_ThrowsException()
    {
        Assert.ThrowsAny<Exception>(() => "not json".Diff("{\"a\":1}"));
    }

    [Fact]
    public void Diff_StringString_InvalidJsonRight_ThrowsException()
    {
        Assert.ThrowsAny<Exception>(() => "{\"a\":1}".Diff("not json"));
    }

    [Fact]
    public void Diff_StringString_UnterminatedObject_ThrowsException()
    {
        Assert.ThrowsAny<Exception>(() => "{\"a\":1".Diff("{\"a\":2}"));
    }

    [Fact]
    public void Diff_StringString_DuplicateKeys_LastWins()
    {
        // Verify that duplicate key behavior is documented and consistent
        // This should not throw, but should use last-wins policy
        var changes = "{\"a\":1,\"a\":2}".Diff("{\"a\":2}");
        Assert.Empty(changes);
    }

    [Fact]
    public void Diff_StringString_DuplicateKeysWithDifferentValues_ReportsChange()
    {
        // When last values differ, should report a single change
        var changes = "{\"a\":1,\"a\":2}".Diff("{\"a\":2,\"a\":3}");
        var change = Assert.Single(changes);
        Assert.Equal(ChangeKind.Changed, change.Kind);
        Assert.Equal("/a", change.Path);
    }

    #endregion

    #region DeepEquals(string, string) validation

    [Fact]
    public void DeepEquals_StringString_NullLeft_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => ((string)null!).DeepEquals("{\"a\":1}"));
        Assert.Equal("left", ex.ParamName);
    }

    [Fact]
    public void DeepEquals_StringString_NullRight_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => "{\"a\":1}".DeepEquals(null!));
        Assert.Equal("right", ex.ParamName);
    }

    [Fact]
    public void DeepEquals_StringString_EmptyLeft_ThrowsArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() => string.Empty.DeepEquals("{\"a\":1}"));
        Assert.Equal("left", ex.ParamName);
    }

    [Fact]
    public void DeepEquals_StringString_WhitespaceLeft_ThrowsArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() => "   \n\t  ".DeepEquals("{\"a\":1}"));
        Assert.Equal("left", ex.ParamName);
    }

    [Fact]
    public void DeepEquals_StringString_EmptyRight_ThrowsArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() => "{\"a\":1}".DeepEquals(string.Empty));
        Assert.Equal("right", ex.ParamName);
    }

    [Fact]
    public void DeepEquals_StringString_WhitespaceRight_ThrowsArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() => "{\"a\":1}".DeepEquals("   \n\t  "));
        Assert.Equal("right", ex.ParamName);
    }

    [Fact]
    public void DeepEquals_StringString_InvalidJsonLeft_ThrowsException()
    {
        Assert.ThrowsAny<Exception>(() => "not json".DeepEquals("{\"a\":1}"));
    }

    [Fact]
    public void DeepEquals_StringString_InvalidJsonRight_ThrowsException()
    {
        Assert.ThrowsAny<Exception>(() => "{\"a\":1}".DeepEquals("not json"));
    }

    [Fact]
    public void DeepEquals_StringString_DuplicateKeys_LastWins()
    {
        // Verify duplicate key behavior for DeepEquals
        Assert.True("{\"a\":1,\"a\":2}".DeepEquals("{\"a\":2}"));
        Assert.False("{\"a\":2,\"a\":1}".DeepEquals("{\"a\":2}"));
    }

    #endregion

    #region Stream, span and async validation

    [Fact]
    public void Diff_Stream_InvalidJsonLeft_ThrowsJsonDiffException()
    {
        using var left = new MemoryStream(Encoding.UTF8.GetBytes("not json"));
        using var right = new MemoryStream(Encoding.UTF8.GetBytes("{\"a\":1}"));

        var ex = Assert.Throws<JsonDiffException>(() => JsonDifferExtensions.Diff(left, right));
        Assert.IsAssignableFrom<JsonException>(ex.InnerException);
    }

    [Fact]
    public void Diff_Stream_InvalidJsonRight_ThrowsJsonDiffException()
    {
        using var left = new MemoryStream(Encoding.UTF8.GetBytes("{\"a\":1}"));
        using var right = new MemoryStream(Encoding.UTF8.GetBytes("{\"a\":"));

        Assert.Throws<JsonDiffException>(() => JsonDifferExtensions.Diff(left, right));
    }

    [Fact]
    public void Diff_Span_InvalidJsonLeft_ThrowsJsonDiffException()
    {
        var left = Encoding.UTF8.GetBytes("not json");
        var right = Encoding.UTF8.GetBytes("{\"a\":1}");

        var ex = Assert.Throws<JsonDiffException>(() => JsonDifferExtensions.Diff(left, right));
        Assert.IsAssignableFrom<JsonException>(ex.InnerException);
    }

    [Fact]
    public void Diff_Span_EmptyLeftOnly_ThrowsArgumentException()
    {
        var left = Array.Empty<byte>();
        var right = Encoding.UTF8.GetBytes("{\"a\":1}");

        var ex = Assert.Throws<ArgumentException>(() => JsonDifferExtensions.Diff(left, right));
        Assert.Equal("leftUtf8", ex.ParamName);
    }

    [Fact]
    public void Diff_Span_EmptyRightOnly_ThrowsArgumentException()
    {
        var left = Encoding.UTF8.GetBytes("{\"a\":1}");
        var right = Array.Empty<byte>();

        var ex = Assert.Throws<ArgumentException>(() => JsonDifferExtensions.Diff(left, right));
        Assert.Equal("rightUtf8", ex.ParamName);
    }

    [Fact]
    public void Diff_Span_BothEmpty_ThrowsArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() => JsonDifferExtensions.Diff(Array.Empty<byte>(), Array.Empty<byte>()));
        Assert.Equal("leftUtf8", ex.ParamName);
    }

    [Fact]
    public void DeepEquals_Span_InvalidJsonRight_ThrowsJsonDiffException()
    {
        var left = Encoding.UTF8.GetBytes("{\"a\":1}");
        var right = Encoding.UTF8.GetBytes("not json");

        Assert.Throws<JsonDiffException>(() => JsonDifferExtensions.DeepEquals(left, right));
    }

    [Fact]
    public void DeepEquals_Span_OneEmpty_ThrowsArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() => JsonDifferExtensions.DeepEquals(Array.Empty<byte>(), Encoding.UTF8.GetBytes("{\"a\":1}")));
        Assert.Equal("leftUtf8", ex.ParamName);
    }

    [Fact]
    public async Task DiffAsync_Stream_InvalidJson_ThrowsJsonDiffException()
    {
        using var left = new MemoryStream(Encoding.UTF8.GetBytes("{\"a\":1}"));
        using var right = new MemoryStream(Encoding.UTF8.GetBytes("{\"a\":1"));

        await Assert.ThrowsAsync<JsonDiffException>(() => JsonDifferExtensions.DiffAsync(left, right));
    }

    [Fact]
    public async Task DiffAsync_CanceledAfterParsing_ThrowsOperationCanceledException()
    {
        // Arrange: the token is canceled only when the right stream reports end-of-data, i.e. after
        // both documents have been parsed. The diff walk must then observe the cancellation.
        using var cts = new CancellationTokenSource();
        using var left = new MemoryStream(Encoding.UTF8.GetBytes("{\"a\":1}"));
        using var right = new CancelAtEndStream(Encoding.UTF8.GetBytes("{\"a\":2}"), cts);

        // Act & Assert
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            JsonDifferExtensions.DiffAsync(left, right, cancellationToken: cts.Token));
    }

    /// <summary>
    /// A memory stream that cancels the supplied token when it is read to the end. It deliberately
    /// ignores the token passed to reads so that only the post-parse comparison can observe cancellation.
    /// </summary>
    private sealed class CancelAtEndStream : MemoryStream
    {
        private readonly CancellationTokenSource _cts;

        public CancelAtEndStream(byte[] buffer, CancellationTokenSource cts)
            : base(buffer)
        {
            _cts = cts;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            int read = Read(buffer.Span);
            if (read == 0)
            {
                _cts.Cancel();
            }

            return ValueTask.FromResult(read);
        }
    }

    #endregion
}
