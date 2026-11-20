namespace Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

/// <summary>
/// The statuses of a Paddle transaction this plugin acts on (<c>draft</c>, <c>ready</c>, <c>paid</c>, <c>completed</c>,
/// <c>canceled</c>). Every other word Paddle sends, such as <c>billed</c> or <c>past_due</c>, reads as
/// <see cref="Unknown"/> and is handled like any status that is not finished. Read with
/// <see cref="PaddleWire.Parse{TEnum}"/>. Values start at 1.
/// </summary>
internal enum PaddleTransactionStatus
{
    /// <summary>A status this plugin does not act on; treated as not finished and not cancelable.</summary>
    Unknown = 1,

    /// <summary>The transaction exists and is not ready to be paid yet; it can still be canceled.</summary>
    Draft = 2,

    /// <summary>The transaction is ready: the payer can open the checkout and pay; it can still be canceled.</summary>
    Ready = 3,

    /// <summary>The payment was received; Paddle has not finished processing the transaction yet.</summary>
    Paid = 4,

    /// <summary>The payment was received and Paddle finished processing the transaction.</summary>
    Completed = 5,

    /// <summary>The transaction was canceled and can no longer be paid.</summary>
    Canceled = 6,
}
