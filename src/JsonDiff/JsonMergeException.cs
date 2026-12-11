using System;
using System.Text.Json;

namespace JsonDiff;

/// <summary>
/// The exception that is thrown when <see cref="JsonMergePatchFormatter"/> fails while writing a
/// JSON Merge Patch document because of an underlying JSON or writer error.
/// </summary>
/// <remarks>
/// The original <see cref="JsonException"/> or <see cref="InvalidOperationException"/> is preserved
/// as <see cref="Exception.InnerException"/>. The <see cref="Path"/> is the RFC 6901 pointer of the
/// node being written when the failure occurred, with reference tokens escaped. Input-validation and
/// unsupported-change errors are not wrapped by this exception and keep their original types.
/// </remarks>
public sealed class JsonMergeException : Exception
{
    /// <summary>
    /// Identifies the category of failure that a <see cref="JsonMergeException"/> reports.
    /// </summary>
    public enum ErrorCode
    {
        /// <summary>A <see cref="JsonException"/> was raised while writing the merge patch.</summary>
        InvalidPatch,

        /// <summary>An <see cref="InvalidOperationException"/> was raised by the JSON writer or a JSON element while writing the merge patch.</summary>
        InvalidOperation,
    }

    /// <summary>
    /// Gets the category of the failure.
    /// </summary>
    public ErrorCode Code { get; }

    /// <summary>
    /// Gets the RFC 6901 JSON Pointer of the node being written when the failure occurred.
    /// The root document is the empty string.
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="JsonMergeException"/> class.
    /// </summary>
    /// <param name="code">The category of the failure.</param>
    /// <param name="message">The message that describes the error. It does not include document data.</param>
    /// <param name="path">The RFC 6901 pointer of the node being written when the failure occurred.</param>
    /// <param name="innerException">The exception that caused this failure.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is <c>null</c>.</exception>
    public JsonMergeException(ErrorCode code, string message, string path, Exception? innerException)
        : base(message, innerException)
    {
        Code = code;
        Path = path ?? throw new ArgumentNullException(nameof(path));
    }
}
