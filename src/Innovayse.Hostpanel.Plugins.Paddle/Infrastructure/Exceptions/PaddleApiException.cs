using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions;

/// <summary>
/// A call to Paddle failed: Paddle refused it, answered with something unreadable, did not answer, or the refund or the
/// cancel it made did not happen. The message names the operation, the kind of failure, the HTTP status, Paddle's error code and its
/// request id, and nothing else: no response body, no credential and no payer data.
/// </summary>
internal sealed class PaddleApiException : Exception
{
    /// <summary>Initializes the exception.</summary>
    /// <param name="operation">What was being done, for example <c>create transaction</c>.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="httpStatus">The HTTP status, or zero when there was none.</param>
    /// <param name="errorCode">Paddle's error code, or <see langword="null"/> when it gave none.</param>
    /// <param name="requestId">Paddle's request id, or <see langword="null"/> when it gave none.</param>
    /// <param name="innerException">The exception that caused the failure, if any.</param>
    public PaddleApiException(
        string operation,
        PaddleFailureKind kind,
        int httpStatus = 0,
        string? errorCode = null,
        string? requestId = null,
        Exception? innerException = null)
        : base(BuildMessage(operation, kind, httpStatus, errorCode, requestId), innerException)
    {
        Kind = kind;
        HttpStatus = httpStatus;
        ErrorCode = errorCode;
        RequestId = requestId;
    }

    /// <summary>Gets why the call failed.</summary>
    public PaddleFailureKind Kind { get; }

    /// <summary>Gets the HTTP status, or zero when there was none.</summary>
    public int HttpStatus { get; }

    /// <summary>Gets Paddle's error code (for example <c>not_found</c>), or <see langword="null"/>.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets Paddle's request id, which Paddle support can look up, or <see langword="null"/>.</summary>
    public string? RequestId { get; }

    /// <summary>Builds the message from the parts that are safe to show.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="httpStatus">The HTTP status, or zero.</param>
    /// <param name="errorCode">Paddle's error code, or <see langword="null"/>.</param>
    /// <param name="requestId">Paddle's request id, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    private static string BuildMessage(string operation, PaddleFailureKind kind, int httpStatus, string? errorCode, string? requestId)
    {
        var reason = kind switch
        {
            PaddleFailureKind.Transport => "no usable response",
            PaddleFailureKind.Refused or PaddleFailureKind.NotFound => $"HTTP {httpStatus}",
            PaddleFailureKind.UnreadableAnswer => "unreadable answer",
            PaddleFailureKind.IncompleteRefundList => "the refund list is incomplete",
            PaddleFailureKind.RefundNotDone => "the refund was not made",
            PaddleFailureKind.NotCanceled => "the transaction was not canceled",
            _ => "unknown failure",
        };
        var code = string.IsNullOrEmpty(errorCode) ? string.Empty : $" {errorCode}";
        var request = string.IsNullOrEmpty(requestId) ? string.Empty : $" (request id {requestId})";
        return $"Paddle {operation} failed: {reason}{code}{request}.";
    }
}
