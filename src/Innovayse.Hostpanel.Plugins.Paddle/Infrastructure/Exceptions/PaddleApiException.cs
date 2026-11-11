namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions;

/// <summary>
/// A call to Paddle failed: Paddle refused it, answered with something unreadable, or did not answer. The message names
/// the operation, the HTTP status, Paddle's error code and its request id, and nothing else: no response body, no
/// credential and no payer data.
/// </summary>
public sealed class PaddleApiException : Exception
{
    /// <summary>The <see cref="HttpStatus"/> of a failure that produced no HTTP status (a timeout or a broken connection).</summary>
    public const int TransportFailure = 0;

    /// <summary>Initializes the exception.</summary>
    /// <param name="operation">What was being done, for example <c>create transaction</c>.</param>
    /// <param name="httpStatus">The HTTP status, or <see cref="TransportFailure"/>.</param>
    /// <param name="errorCode">Paddle's error code, or <see langword="null"/> when it gave none.</param>
    /// <param name="requestId">Paddle's request id, or <see langword="null"/> when it gave none.</param>
    /// <param name="innerException">The exception that caused the failure, if any.</param>
    public PaddleApiException(
        string operation,
        int httpStatus,
        string? errorCode,
        string? requestId,
        Exception? innerException = null)
        : base(BuildMessage(operation, httpStatus, errorCode, requestId), innerException)
    {
        Operation = operation;
        HttpStatus = httpStatus;
        ErrorCode = errorCode;
        RequestId = requestId;
    }

    /// <summary>Gets what was being done when the call failed.</summary>
    public string Operation { get; }

    /// <summary>Gets the HTTP status, or <see cref="TransportFailure"/> when there was none.</summary>
    public int HttpStatus { get; }

    /// <summary>Gets Paddle's error code (for example <c>not_found</c>), or <see langword="null"/>.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets Paddle's request id, which Paddle support can look up, or <see langword="null"/>.</summary>
    public string? RequestId { get; }

    /// <summary>Builds the message from the parts that are safe to show.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="httpStatus">The HTTP status, or <see cref="TransportFailure"/>.</param>
    /// <param name="errorCode">Paddle's error code, or <see langword="null"/>.</param>
    /// <param name="requestId">Paddle's request id, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    private static string BuildMessage(string operation, int httpStatus, string? errorCode, string? requestId)
    {
        var status = httpStatus == TransportFailure ? "no usable response" : $"HTTP {httpStatus}";
        var code = string.IsNullOrEmpty(errorCode) ? string.Empty : $" {errorCode}";
        var request = string.IsNullOrEmpty(requestId) ? string.Empty : $" (request id {requestId})";
        return $"Paddle {operation} failed: {status}{code}{request}.";
    }
}
