using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Application;

/// <summary>
/// Maps Paddle's payment error codes to the host's gateway-neutral <see cref="PaymentFailureReason"/>. Only the enum value
/// leaves the plugin for the client; Paddle's own code never does.
/// </summary>
internal static class PaddleFailureReasons
{
    /// <summary>Maps one error code. Every code has a reason; one Paddle adds later reads as <see cref="PaymentFailureReason.Declined"/>.</summary>
    /// <param name="code">The error code of the failed attempt.</param>
    /// <returns>The reason for the host.</returns>
    public static PaymentFailureReason From(PaddlePaymentErrorCode code) => code switch
    {
        PaddlePaymentErrorCode.AuthenticationFailed => PaymentFailureReason.AuthenticationFailed,
        PaddlePaymentErrorCode.PaymentAttemptExpired => PaymentFailureReason.AuthenticationFailed,
        PaddlePaymentErrorCode.BlockedByPolicy => PaymentFailureReason.FraudSuspected,
        PaddlePaymentErrorCode.Fraud => PaymentFailureReason.FraudSuspected,
        PaddlePaymentErrorCode.BlockedCard => PaymentFailureReason.PaymentMethodBlocked,
        PaddlePaymentErrorCode.DeclinedNotRetryable => PaymentFailureReason.PaymentMethodBlocked,
        PaddlePaymentErrorCode.ExpiredCard => PaymentFailureReason.ExpiredPaymentMethod,
        PaddlePaymentErrorCode.InvalidPaymentDetails => PaymentFailureReason.InvalidPaymentDetails,
        PaddlePaymentErrorCode.RedactedPaymentMethod => PaymentFailureReason.InvalidPaymentDetails,
        PaddlePaymentErrorCode.NotEnoughBalance => PaymentFailureReason.InsufficientFunds,
        PaddlePaymentErrorCode.InvalidAmount => PaymentFailureReason.LimitExceeded,
        PaddlePaymentErrorCode.TransactionNotPermitted => PaymentFailureReason.LimitExceeded,
        PaddlePaymentErrorCode.PreferredNetworkNotSupported => PaymentFailureReason.PaymentMethodNotSupported,
        PaddlePaymentErrorCode.PrepaidCardNotSupported => PaymentFailureReason.PaymentMethodNotSupported,
        PaddlePaymentErrorCode.IssuerUnavailable => PaymentFailureReason.ProcessingError,
        PaddlePaymentErrorCode.PspError => PaymentFailureReason.ProcessingError,
        PaddlePaymentErrorCode.SystemError => PaymentFailureReason.ProcessingError,
        _ => PaymentFailureReason.Declined,
    };
}
