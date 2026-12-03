namespace Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

/// <summary>
/// The <c>payments[].error_code</c> values Paddle documents for a failed payment attempt of a transaction
/// (developer.paddle.com, Transactions, the transaction entity). Read with <see cref="PaddleWire.Parse{TEnum}"/>; a code
/// Paddle adds later reads as <see cref="Unknown"/>. Values start at 1.
/// </summary>
internal enum PaddlePaymentErrorCode
{
    /// <summary><c>unknown</c>, or any code this plugin does not know.</summary>
    Unknown = 1,

    /// <summary><c>already_canceled</c>: not typically returned for payments.</summary>
    AlreadyCanceled = 2,

    /// <summary><c>already_refunded</c>: not typically returned for payments.</summary>
    AlreadyRefunded = 3,

    /// <summary><c>authentication_failed</c>: the authentication challenge (for example 3DS2) was not successful.</summary>
    AuthenticationFailed = 4,

    /// <summary><c>blocked_by_policy</c>: blocked by one of the seller's configured policy checks.</summary>
    BlockedByPolicy = 5,

    /// <summary><c>blocked_card</c>: the card is frozen, lost, damaged or stolen.</summary>
    BlockedCard = 6,

    /// <summary><c>canceled</c>: the customer asked for the recurring-payment mandate to be canceled.</summary>
    Canceled = 7,

    /// <summary><c>declined</c>: declined with no other information.</summary>
    Declined = 8,

    /// <summary><c>declined_not_retryable</c>: declined and the issuer says not to retry (account closed or permission revoked).</summary>
    DeclinedNotRetryable = 9,

    /// <summary><c>expired_card</c>: the issuer says the card is expired.</summary>
    ExpiredCard = 10,

    /// <summary><c>fraud</c>: flagged as potentially fraudulent.</summary>
    Fraud = 11,

    /// <summary><c>invalid_amount</c>: the amount is too high or too low for the issuer or provider.</summary>
    InvalidAmount = 12,

    /// <summary><c>invalid_payment_details</c>: the provider says the payment method is not valid.</summary>
    InvalidPaymentDetails = 13,

    /// <summary><c>issuer_unavailable</c>: the provider could not reach the issuer.</summary>
    IssuerUnavailable = 14,

    /// <summary><c>not_enough_balance</c>: insufficient funds, or fund limits reached.</summary>
    NotEnoughBalance = 15,

    /// <summary><c>payment_attempt_expired</c>: the customer did not complete the payment before it expired.</summary>
    PaymentAttemptExpired = 16,

    /// <summary><c>preferred_network_not_supported</c>: the card network the customer chose is not supported.</summary>
    PreferredNetworkNotSupported = 17,

    /// <summary><c>prepaid_card_not_supported</c>: prepaid cards are blocked on the Paddle account.</summary>
    PrepaidCardNotSupported = 18,

    /// <summary><c>psp_error</c>: something went wrong at the payment service provider.</summary>
    PspError = 19,

    /// <summary><c>redacted_payment_method</c>: the provider did not receive the payment method details.</summary>
    RedactedPaymentMethod = 20,

    /// <summary><c>system_error</c>: something went wrong on the Paddle platform.</summary>
    SystemError = 21,

    /// <summary><c>transaction_not_permitted</c>: the issuer does not allow this payment (account limits, legal or compliance).</summary>
    TransactionNotPermitted = 22,
}
