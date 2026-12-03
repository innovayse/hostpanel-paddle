using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Domain;

/// <summary>One payment attempt of a transaction (<c>payments[]</c>), as far as this plugin reads it.</summary>
/// <param name="Status">The attempt's status word, for example <c>error</c> or <c>captured</c>.</param>
/// <param name="ErrorCode">Paddle's <c>error_code</c> of a failed attempt; <see langword="null"/> when it did not fail.</param>
/// <param name="CreatedAt">When the attempt was made, to find the latest one; <see langword="null"/> when Paddle did not say.</param>
internal sealed record PaddlePaymentAttempt(string? Status, string? ErrorCode, DateTimeOffset? CreatedAt)
{
    /// <summary>Gets <see cref="ErrorCode"/> read as a known code; <see langword="null"/> when the attempt carries none.</summary>
    public PaddlePaymentErrorCode? ErrorKind =>
        string.IsNullOrEmpty(ErrorCode) ? null : PaddleWire.Parse(ErrorCode, PaddlePaymentErrorCode.Unknown);
}
